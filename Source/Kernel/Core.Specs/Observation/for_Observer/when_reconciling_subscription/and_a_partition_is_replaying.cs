// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_reconciling_subscription;

/// <summary>
/// A partition replay delivers through the live subscription: reconciling would replace the binding under it.
/// </summary>
public class and_a_partition_is_replaying : given.an_observer
{
    async Task Establish()
    {
        await _observer.Subscribe<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero);
        _stateStorage.State.ReplayingPartitions.Add("partition");
        HasOutstandingJobs(new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Request = new ReplayObserverPartitionRequest(_observerKey, ObserverType.Projection, "partition", EventSequenceNumber.First, EventSequenceNumber.Max, [EventType.Unknown])
        });
        _storageStats.ResetCounts();
    }

    Task Because() => _observer.ReconcileSubscription<NullObserverSubscriber>(ObserverType.Projection, [EventType.Unknown], SiloAddress.Zero, false);

    [Fact] async Task should_keep_the_partition_replaying() => (await _observer.GetState()).ReplayingPartitions.ShouldContain((Key)"partition");
    [Fact] void should_not_write_state() => _storageStats.Writes.ShouldEqual(0);
}
