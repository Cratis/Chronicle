// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_replay_does_not_run;

public class and_another_replay_is_queued : given.an_observer_with_counts_for_a_partition_whose_replay_does_not_run
{
    void Establish() => ReplayJobStarts(JobId.New());

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.ReplayPartition(_partition, [_replayed]);
        await _observer.ReleaseRefusedPartitionReplay(_partition, _heldBack);
    }

    [Fact] void should_restore_the_counts_the_queued_replay_does_not_replace() => _stored.Single().ShouldEqual(new KeyValuePair<EventTypeId, EventCount>(_other, 3UL));
    [Fact] void should_only_leave_the_queued_type_out_of_the_total() => Total.ShouldEqual((EventCount)13UL);
    [Fact] void should_hold_the_partition_for_the_queued_replay() => _stateStorage.State.ReplayingPartitions.ShouldContain(_partition);
}
