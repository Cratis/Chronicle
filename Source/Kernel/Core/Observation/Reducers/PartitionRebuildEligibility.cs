// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers;

/// <summary>
/// Represents whether a reducer can rebuild the read model of one partition away from the stored one.
/// </summary>
/// <param name="Reducer">The definition of the reducer.</param>
/// <param name="Sink">The sink holding the read model, or null when the read model can not be rebuilt.</param>
/// <param name="Reason">Why the read model can not be rebuilt, or null when it can.</param>
public record PartitionRebuildEligibility(ReducerDefinition Reducer, ISink? Sink, string? Reason)
{
    /// <summary>
    /// Gets a value indicating whether the read model of a partition can be rebuilt.
    /// </summary>
    public bool IsEligible => Reason is null;

    /// <summary>
    /// Decides whether a reducer can rebuild the read model of one partition.
    /// </summary>
    /// <param name="observerKey">The key of the reducer.</param>
    /// <param name="storage">The storage for the cluster.</param>
    /// <param name="releases">The releases the cluster runs.</param>
    /// <returns>The decision.</returns>
    public static async Task<PartitionRebuildEligibility> For(ObserverKey observerKey, IStorage storage, IClusterReleases? releases)
    {
        var eventStore = storage.GetEventStore(observerKey.EventStore);
        var reducer = await eventStore.Reducers.Get(observerKey.ObserverId.Value);
        if (!reducer.IsActive)
        {
            return new(reducer, null, "the reducer is not active");
        }

        if (BranchScope.TryParse(observerKey.Namespace, out _))
        {
            return new(reducer, null, "the namespace is a branch or a rehearsal");
        }

        if (!SettleWritesFloor.IsReached(releases))
        {
            return new(reducer, null, "not every silo can settle the writes it holds back");
        }

        // Replacing the whole read model would remove what the other observer wrote.
        if (await OtherBuilderOf(reducer.ReadModel, observerKey, eventStore) is { } other)
        {
            return new(reducer, null, $"'{other}' builds the same read model. If '{other}' no longer exists in your code, remove that observer explicitly");
        }

        var readModel = await eventStore.ReadModels.Get(reducer.ReadModel);
        var sink = await eventStore.GetNamespace(observerKey.Namespace).Sinks.GetWithoutProvisioning(readModel);
        return sink.SupportsIsolatedReplace
            ? new(reducer, sink, null)
            : new(reducer, null, "the sink can not replace a single read model");
    }

    static async Task<string?> OtherBuilderOf(ReadModelIdentifier readModel, ObserverKey observerKey, IEventStoreStorage eventStore)
    {
        var projections = await eventStore.Projections.GetAll();
        var reducers = await eventStore.Reducers.GetAll();
        return projections.Where(_ => _.ReadModel == readModel).Select(_ => _.Identifier.Value)
            .Concat(reducers.Where(_ => _.ReadModel == readModel).Select(_ => _.Identifier.Value))
            .FirstOrDefault(_ => _ != observerKey.ObserverId.Value);
    }
}
