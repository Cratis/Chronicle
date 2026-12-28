// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

extern alias KernelConcepts;
extern alias KernelCore;

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.Core.Internal;
using KernelAppendedEvent = KernelConcepts::Cratis.Chronicle.Concepts.Events.AppendedEvent;
using KernelEventSequenceId = KernelConcepts::Cratis.Chronicle.Concepts.EventSequences.EventSequenceId;
using KernelEventStoreName = KernelConcepts::Cratis.Chronicle.Concepts.EventStoreName;
using KernelKey = KernelConcepts::Cratis.Chronicle.Concepts.Keys.Key;
using KernelNamespaceName = KernelConcepts::Cratis.Chronicle.Concepts.EventStoreNamespaceName;
using KernelObserver = KernelCore::Cratis.Chronicle.Observation.IObserver;
using KernelObserverId = KernelConcepts::Cratis.Chronicle.Concepts.Observation.ObserverId;
using KernelObserverKey = KernelConcepts::Cratis.Chronicle.Concepts.Observation.ObserverKey;

namespace Cratis.Chronicle.Integration.Clustering.for_OwnerlessPartitionReplay.given;

/// <summary>
/// Puts a partition of a client reducer in the state a replay leaves behind when no job owns it any more.
/// </summary>
public static class a_held_partition
{
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(90);

    public static KernelObserver Observer<TReducer>(OwnerlessReplayFixture fixture) =>
        fixture.SiloServices.GetRequiredService<IGrainFactory>().GetGrain<KernelObserver>(new KernelObserverKey(
            typeof(TReducer).FullName!,
            (KernelEventStoreName)Constants.EventStore,
            KernelNamespaceName.Default,
            KernelEventSequenceId.Log));

    public static IEventStoreNamespaceStorage NamespaceStorage(IServiceProvider services) =>
        services.GetRequiredService<IStorage>()
            .GetEventStore((KernelEventStoreName)Constants.EventStore)
            .GetNamespace(KernelNamespaceName.Default);

    public static async Task<string> ContainerNameOf<TReducer>(IServiceProvider services)
    {
        var eventStore = services.GetRequiredService<IStorage>().GetEventStore((KernelEventStoreName)Constants.EventStore);
        var reducer = await eventStore.Reducers.Get(typeof(TReducer).FullName!);
        return (await eventStore.ReadModels.Get(reducer.ReadModel)).ContainerName.Value;
    }

    public static async Task<ISink> SinkOn<TReducer>(IServiceProvider services)
    {
        // The sink a silo uses for the read model of a reducer; the same instance its observer grain service gets.
        var eventStore = services.GetRequiredService<IStorage>().GetEventStore((KernelEventStoreName)Constants.EventStore);
        var reducer = await eventStore.Reducers.Get(typeof(TReducer).FullName!);
        var readModel = await eventStore.ReadModels.Get(reducer.ReadModel);
        return await NamespaceStorage(services).Sinks.GetWithoutProvisioning(readModel);
    }

    public static async Task BufferCount(ISink sink, KernelKey key, int count, ulong sequenceNumber)
    {
        // Leaves a write held back in an open bulk window of the sink.
        await sink.BeginBulk();
        var changeset = new Changeset<KernelAppendedEvent, ExpandoObject>(new ObjectComparer(), KernelAppendedEvent.Empty(), new ExpandoObject());
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["Count"] = count;
        changeset.ReplaceState(state, [new PropertyDifference(new PropertyPath("Count"), null, count)]);
        await sink.ApplyChanges(key, changeset, sequenceNumber);
    }

    public static async Task Hold<TReducer>(OwnerlessReplayFixture fixture, KernelKey partition, ulong heldBackFrom)
    {
        // Deactivates the observer and stores the hold and its claim; the next activation finds no job for them.
        await Observer<TReducer>(fixture).AsReference<IGrainManagementExtension>().DeactivateOnIdle();
        var observers = NamespaceStorage(fixture.SiloServices).Observers;
        KernelObserverId observerId = typeof(TReducer).FullName!;

        await ReadinessWait.Until(
            async () =>
            {
                var current = await observers.GetVersioned(observerId);
                var held = current.State with
                {
                    ReplayingPartitions = new HashSet<KernelKey> { partition },
                    PartitionClaims = [new PartitionClaim(partition, ClaimHolderKind.PartitionReplay, null, new(1UL), heldBackFrom, [])],
                    OwnershipRevision = 1UL
                };
                return await observers.Save(held, KernelEventSequenceId.Log, current.Revision);
            },
            saved => saved.Outcome == ObserverStateSaveOutcome.Saved,
            Timeout);
    }

    public static async Task<bool> IsHeld<TReducer>(OwnerlessReplayFixture fixture, KernelKey partition) =>
        (await NamespaceStorage(fixture.SiloServices).Observers.Get(typeof(TReducer).FullName!)).ReplayingPartitions.Contains(partition);
}
