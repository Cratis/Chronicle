// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Preflights a complete definition change before any member of the batch is persisted.
/// </summary>
internal static class ReadModelDefinitionProvenance
{
    /// <summary>
    /// Gets the namespaces whose destinations must be validated.
    /// </summary>
    /// <param name="store">The event store storage.</param>
    /// <returns>The namespaces, including the default and unset scopes.</returns>
    internal static async Task<EventStoreNamespaceName[]> GetNamespaces(IEventStoreStorage store) =>
        (await store.Namespaces.GetAll()).Select(_ => _.Name)
            .Append(EventStoreNamespaceName.Default).Append(EventStoreNamespaceName.NotSet).Distinct().ToArray();

    /// <summary>
    /// Validates every destination before persisting any definition in the batch.
    /// </summary>
    /// <param name="storage">The storage.</param>
    /// <param name="provenance">The database provenance coordinator.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="definitions">The submitted definitions.</param>
    /// <param name="namespaces">The namespace snapshot, if already read for registration.</param>
    /// <param name="sinkConfigurations">The sink resolver, if available to identify equivalent destinations.</param>
    /// <returns>The validation task.</returns>
    internal static async Task Ensure(
        IStorage storage,
        IReadModelSinkProvenance provenance,
        EventStoreName eventStore,
        IEnumerable<ReadModelDefinition> definitions,
        EventStoreNamespaceName[]? namespaces = null,
        ISinkConfigurations? sinkConfigurations = null)
    {
        await provenance.Preserve(eventStore);
        var store = storage.GetEventStore(eventStore);
        namespaces ??= await GetNamespaces(store);
        var validated = new HashSet<(EventStoreNamespaceName, Destination)>();
        foreach (var definition in definitions)
        {
            var retained = await store.ReadModels.FindOrDefault(definition.Identifier);
            var retainedDestination = retained is null ? null : GetDestination(retained, sinkConfigurations);
            var submittedDestination = GetDestination(definition, sinkConfigurations);
            foreach (var @namespace in namespaces)
            {
                if (retained is not null) await EnsureDestination(@namespace, retained, retainedDestination);
                await EnsureDestination(@namespace, definition, submittedDestination);
            }
        }

        async Task EnsureDestination(EventStoreNamespaceName @namespace, ReadModelDefinition definition, Destination? destination)
        {
            if (destination is null || validated.Add((@namespace, destination.Value)))
            {
                await provenance.EnsureReadable(eventStore, @namespace, definition);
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
