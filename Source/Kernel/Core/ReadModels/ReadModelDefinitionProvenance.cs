// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;
using Cratis.Chronicle.Storage.Sinks;
using Grpc.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Preflights a complete definition change before any member of the batch is persisted.
/// </summary>
internal static class ReadModelDefinitionProvenance
{
    /// <summary>
    /// Reads the namespace identities and their creation timestamps for registration preflight.
    /// </summary>
    /// <param name="storage">The storage.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="services">The services used to resolve the provenance logger on failure.</param>
    /// <returns>The event store storage and current namespace snapshot.</returns>
    /// <exception cref="RpcException">The snapshot could not be read.</exception>
    internal static async Task<(IEventStoreStorage Store, NamespaceState[] Namespaces)> ReadNamespaceSnapshot(
        IStorage storage,
        EventStoreName eventStore,
        IServiceProvider services)
    {
        try
        {
            var store = storage.GetEventStore(eventStore);
            return (store, (await store.Namespaces.GetAll()).ToArray());
        }
        catch (Exception exception) when (exception is not RpcException)
        {
            services.GetService<ILogger<ReadModelSinkProvenance>>()?.InventoryUnavailable(eventStore, exception);
            throw new RpcException(new Status(StatusCode.PermissionDenied, SystemStoreAccess.Refused));
        }
    }

    /// <summary>
    /// Preserves evidence and validates every destination before persisting any definition in the batch.
    /// </summary>
    /// <param name="storage">The storage.</param>
    /// <param name="provenance">The database provenance coordinator.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="definitions">The submitted definitions.</param>
    /// <returns>The validation task.</returns>
    internal static async Task Ensure(
        IStorage storage,
        IReadModelSinkProvenance provenance,
        EventStoreName eventStore,
        IEnumerable<ReadModelDefinition> definitions)
    {
        await provenance.Preserve(eventStore);
        var store = storage.GetEventStore(eventStore);
        await EnsureDestinations(store, provenance, eventStore, definitions, await store.Namespaces.GetAll());
    }

    /// <summary>
    /// Validates retained and submitted destinations using the supplied namespace snapshot.
    /// </summary>
    /// <param name="store">The event store storage, or null when the retained and submitted definitions are known to match.</param>
    /// <param name="provenance">The database provenance coordinator.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="definitions">The submitted definitions.</param>
    /// <param name="namespaces">The namespace snapshot.</param>
    /// <param name="sinkConfigurations">The sink resolver, if available to identify equivalent destinations.</param>
    /// <returns>The validation task.</returns>
    internal static async Task EnsureDestinations(
        IEventStoreStorage? store,
        IReadModelSinkProvenance provenance,
        EventStoreName eventStore,
        IEnumerable<ReadModelDefinition> definitions,
        IEnumerable<NamespaceState> namespaces,
        ISinkConfigurations? sinkConfigurations = null)
    {
        var names = namespaces.Select(_ => _.Name).Append(EventStoreNamespaceName.Default).Append(EventStoreNamespaceName.NotSet).Distinct().ToArray();
        var ensureReadable = provenance is ReadModelSinkProvenance coordinator
            ? coordinator.BeginReadabilityPass(eventStore)
            : (@namespace, definition) => provenance.EnsureReadable(eventStore, @namespace, definition);
        var validated = new HashSet<(EventStoreNamespaceName, Destination)>();
        foreach (var definition in definitions)
        {
            var retained = store is null ? null : await store.ReadModels.FindOrDefault(definition.Identifier);
            var retainedDestination = retained is null ? null : GetDestination(retained, sinkConfigurations);
            var submittedDestination = GetDestination(definition, sinkConfigurations);
            foreach (var @namespace in names)
            {
                if (retained is not null) await EnsureDestination(@namespace, retained, retainedDestination);
                await EnsureDestination(@namespace, definition, submittedDestination);
            }
        }

        async Task EnsureDestination(EventStoreNamespaceName @namespace, ReadModelDefinition definition, Destination? destination)
        {
            if (destination is null || validated.Add((@namespace, destination.Value)))
            {
                await ensureReadable(@namespace, definition);
            }
        }
    }

    static Destination? GetDestination(ReadModelDefinition definition, ISinkConfigurations? sinkConfigurations)
    {
        var sink = definition.Sink;
        if (sinkConfigurations is null || SinkProvenanceExemptions.IsNonDatabase(sink.Type))
        {
            return new(definition.ContainerName, sink);
        }

        try
        {
            var resolved = sinkConfigurations.ResolveFor(definition, SinkConfigurationRules.IsGraph(sink.Type));

            // Provenance resolves by type, name and container, not the definition's configuration ID.
            return new(definition.ContainerName, new(SinkConfigurationId.None, resolved.Type) { Name = resolved.Name });
        }
        catch (Exception)
        {
            // Do not skip the check or replace its failure: EnsureReadable owns the fail-closed response.
            return null;
        }
    }

    readonly record struct Destination(ReadModelContainerName Container, SinkDefinition Sink);
}
