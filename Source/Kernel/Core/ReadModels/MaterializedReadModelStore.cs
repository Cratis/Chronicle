// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.ProtectedValues;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents an implementation of <see cref="IMaterializedReadModelStore"/> that reads instances from the
/// <see cref="ISink"/> a read model's observer writes to.
/// </summary>
/// <param name="readBindings">The bindings for resolving materialized read destinations.</param>
/// <param name="compliance">The <see cref="IReadModelsCompliance"/> for releasing compliance and security fields before instances leave the kernel.</param>
public class MaterializedReadModelStore(
    IReadModelReadBindings readBindings,
    IReadModelsCompliance compliance) : IMaterializedReadModelStore
{
    /// <summary>
    /// The number of instances read from the sink per round-trip when reading all of them.
    /// </summary>
    const int PageSize = 100;

    /// <inheritdoc/>
    /// <remarks>
    /// A passive read model registers with <see cref="SinkTypeId.None"/> — no observer ever writes to it, so
    /// its sink resolves to a <see cref="NullSink"/> that would answer every read with nothing.
    /// </remarks>
    public bool IsMaterialized(ReadModelDefinition definition) => definition.Sink.Type != SinkTypeId.None;

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindByKey(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        ReadModelDefinition definition,
        Key key)
    {
        var binding = await readBindings.Resolve(eventStore, eventStoreNamespace, definition);
        await binding.Lease.Ensure();
        var instance = await binding.Sink.FindInPrimaryOrDefault(key);
        binding.Lease.Check();
        if (instance is null)
        {
            return null;
        }

        if (binding.Visibility == ReadModelInstanceVisibility.InitializedOnly && ReadModelInitialization.IsUninitialized(instance))
        {
            return null;
        }

        var released = await compliance.Release(
            eventStore,
            eventStoreNamespace,
            definition.GetSchemaForLatestGeneration(),
            instance);
        binding.Lease.Check();
        return released;
    }

    /// <inheritdoc/>
    public async Task<CompositeKeyLookupResult> FindByCompositeKey(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        ReadModelDefinition definition,
        Key key)
    {
        if (!IsMaterialized(definition)) return CompositeKeyLookupResult.NotSupported;
        var binding = await readBindings.Resolve(eventStore, eventStoreNamespace, definition);
        if (binding.Sink is not ISinkCompositeKeyLookup lookup) return CompositeKeyLookupResult.NotSupported;
        await binding.Lease.Ensure();
        var result = await lookup.FindByCompositeKey(key);
        binding.Lease.Check();
        if (result.Outcome != CompositeKeyLookupOutcome.Found) return result;
        var instance = await compliance.Release(eventStore, eventStoreNamespace, definition.GetSchemaForLatestGeneration(), result.Instance!);
        binding.Lease.Check();
        return result with { Instance = instance };
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ExpandoObject>> GetAllInstances(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        ReadModelDefinition definition)
        => (await GetAllInstancesWithReleaseStatus(eventStore, eventStoreNamespace, definition)).Select(row => row.Instance).ToList();

    /// <inheritdoc/>
    public async Task<IEnumerable<(ExpandoObject Instance, bool Released)>> GetAllInstancesWithReleaseStatus(
        EventStoreName eventStore,
        EventStoreNamespaceName eventStoreNamespace,
        ReadModelDefinition definition)
    {
        var binding = await readBindings.Resolve(eventStore, eventStoreNamespace, definition);
        using var scope = ReleaseKeys.BeginScope();
        var schema = definition.GetSchemaForLatestGeneration();
        var instances = new List<(ExpandoObject Instance, bool Released)>();
        var skip = 0;

        while (true)
        {
            var page = await binding.GetInstances(skip, PageSize);
            var pageInstances = page.Instances.ToList();
            if (pageInstances.Count == 0)
            {
                break;
            }

            instances.AddRange(await compliance.ReleaseWithStatus(eventStore, eventStoreNamespace, schema, pageInstances));
            skip += pageInstances.Count;

            if (skip >= page.TotalCount)
            {
                break;
            }
        }

        var released = await ReleaseKeys.Complete<IEnumerable<(ExpandoObject Instance, bool Released)>>(() => instances);
        binding.Lease.Check();
        return released;
    }
}
