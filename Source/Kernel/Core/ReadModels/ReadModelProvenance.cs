// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Stages a complete storage-wide inventory before committing any database's completion.
/// </summary>
/// <param name="storage">The authoritative storage.</param>
internal sealed class ReadModelProvenance(IStorage storage)
{
    readonly Dictionary<SinkProvenanceDatabaseId, Destination> _destinations = [];
    readonly Dictionary<ISinkProvenanceStorage, Destination> _routes = new(ReferenceEqualityComparer.Instance);
    readonly List<Source> _sources = [];

    /// <summary>
    /// Discovers all scopes and commits each incomplete database only after evidence collection succeeds.
    /// </summary>
    /// <param name="requestedStores">The stores requiring admission, including newly registered stores.</param>
    /// <param name="requestedNamespace">The requested destination namespace in those stores, if any.</param>
    /// <param name="requestedModel">The requested definition, if not yet retained.</param>
    /// <returns>The inventory task.</returns>
    internal async Task Inventory(EventStoreName[] requestedStores, EventStoreNamespaceName? requestedNamespace = null, ReadModelDefinition? requestedModel = null)
    {
        foreach (var store in (await storage.GetEventStores()).Concat(requestedStores).Distinct(CaseInsensitiveEventStoreNameComparer.Instance).ToArray())
        {
            var scope = requestedStores.Contains(store, CaseInsensitiveEventStoreNameComparer.Instance) ? requestedNamespace : null;
            var source = await Discover(store, scope);
            if (requestedModel is not null && scope is not null)
            {
                var destination = await AddDestination(source.Storage, scope, requestedModel);
                if (destination is not null) source.Bindings.Add(new(requestedModel, destination));
            }
        }

        await GatherEvidence();

        // No completion is published until discovery and evidence collection for every scope has succeeded.
        foreach (var destination in _destinations.Values.Where(_ => !_.State.IsComplete))
        {
            await destination.Storage.CompleteInventory(destination.RestrictedEvidence);
        }
        foreach (var source in _sources.Where(_ => !_.InventoryComplete)) await source.Storage.MarkSinkProvenanceInventoryComplete();
    }

    async Task GatherEvidence()
    {
        foreach (var source in _sources)
        {
            if (source.Destinations.All(_ => _.State.IsComplete)) continue;
            var restricted = (await LegacyReadModelSinkInventory.Find(source.Storage, includeUnresolved: !source.InventoryComplete)).Select(_ => _.Identifier).ToHashSet();
            foreach (var binding in source.Bindings.Where(_ => restricted.Contains(_.Model.Identifier)))
            {
                binding.Destination.RestrictedEvidence = true;
            }
        }
    }

    async Task<Source> Discover(EventStoreName store, EventStoreNamespaceName? requestedNamespace)
    {
        var eventStore = storage.GetEventStore(store);
        var models = (await eventStore.ReadModels.GetAll()).ToArray();
        var namespaces = (await eventStore.Namespaces.GetAll()).Select(_ => _.Name)
            .Append(EventStoreNamespaceName.Default).Append(EventStoreNamespaceName.NotSet)
            .Append(requestedNamespace ?? EventStoreNamespaceName.NotSet).Distinct().ToArray();
        var source = new Source(eventStore, await eventStore.IsSinkProvenanceInventoryComplete());
        _sources.Add(source);
        foreach (var model in models)
        {
            foreach (var @namespace in namespaces)
            {
                if (await AddDestination(eventStore, @namespace, model) is { } destination)
                {
                    source.Bindings.Add(new(model, destination));
                }
            }
        }
        return source;
    }

    async Task<Destination?> AddDestination(IEventStoreStorage store, EventStoreNamespaceName @namespace, ReadModelDefinition model)
    {
        if (SinkProvenanceExemptions.IsNonDatabase(model.Sink.Type)) return null;
        var provenance = store.GetNamespace(@namespace).Sinks.GetProvenance(model);

        // A namespace can have multiple routes, and providers such as SQL can route by container.
        if (_routes.TryGetValue(provenance, out var bound)) return bound;

        var state = (await provenance.ReadState()).Validate();
        if (!_destinations.TryGetValue(state.DatabaseId, out var destination))
        {
            destination = new(provenance, state);
            _destinations.Add(state.DatabaseId, destination);
        }

        _routes.Add(provenance, destination);
        return destination;
    }

    sealed class Source(IEventStoreStorage storage, bool inventoryComplete)
    {
        /// <summary>
        /// Gets the authoritative producer storage.
        /// </summary>
        internal IEventStoreStorage Storage { get; } = storage;

        /// <summary>
        /// Gets whether one-time legacy evidence was already preserved for this store.
        /// </summary>
        internal bool InventoryComplete { get; } = inventoryComplete;

        /// <summary>
        /// Gets the discovered read-model destination bindings.
        /// </summary>
        internal List<Binding> Bindings { get; } = [];

        /// <summary>
        /// Gets the physical destinations used by this source.
        /// </summary>
        internal IEnumerable<Destination> Destinations => Bindings.Select(_ => _.Destination);
    }

    sealed record Binding(ReadModelDefinition Model, Destination Destination);

    sealed class Destination(ISinkProvenanceStorage storage, SinkProvenanceState state)
    {
        /// <summary>
        /// Gets durable metadata access for the physical destination.
        /// </summary>
        internal ISinkProvenanceStorage Storage { get; } = storage;

        /// <summary>
        /// Gets the state observed before evidence collection.
        /// </summary>
        internal SinkProvenanceState State { get; } = state;

        /// <summary>
        /// Gets or sets whether incomplete inventory discovered restricted evidence.
        /// </summary>
        internal bool RestrictedEvidence { get; set; }
    }
}
