// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_everything_with_counts_not_settled;

public class and_a_partition_replay_is_refused_afterwards : given.an_observer_with_counts_for_a_partition_whose_replay_does_not_run
{
    void Establish()
    {
        ReplayJobStarts(JobId.New());
        FullReplayJobStarts();
    }

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.Replay();
        await _observer.ReleaseRefusedPartitionReplay(_partition, _heldBack);
        await _observer.ReportHandledEvents(_partition, new Dictionary<EventTypeId, EventCount> { [_replayed.Id] = 2UL, [_other] = 3UL }, JobStepId.New(), 44UL);
    }

    [Fact] void should_count_the_replayed_events_once_for_the_partition() => _stored[_replayed.Id].ShouldEqual((EventCount)2UL);
    [Fact] void should_only_have_what_the_full_replay_handled_in_the_total() => Total.ShouldEqual((EventCount)5UL);
}
