// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_replay_does_not_run;

public class and_the_counts_are_still_pending_when_a_queued_replay_runs : given.an_observer_with_counts_for_a_partition_whose_replay_does_not_run
{
    void Establish()
    {
        ReplayJobStarts(JobId.New());
        var failed = false;
        _observerHandledCountsStorage
            .When(_ => _.Increment(_observerId, Arg.Any<IReadOnlyCollection<KeyValuePair<Key, IReadOnlyDictionary<EventTypeId, EventCount>>>>()))
            .Do(_ =>
            {
                if (failed) return;
                failed = true;
                throw new InvalidOperationException("storage unavailable");
            });
    }

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.ReplayPartition(_partition, [_replayed]);
        await _observer.ReleaseRefusedPartitionReplay(_partition, _heldBack);
        await _observer.ReportHandledEvents(_partition, new Dictionary<EventTypeId, EventCount> { [_replayed.Id] = 2UL }, JobStepId.New(), 44UL);
    }

    [Fact] void should_count_the_replayed_events_once_for_the_partition() => _stored[_replayed.Id].ShouldEqual((EventCount)2UL);
    [Fact] void should_restore_the_counts_the_queued_replay_does_not_replace() => _stored[_other].ShouldEqual((EventCount)3UL);
    [Fact] void should_count_the_replayed_events_once_in_the_total() => Total.ShouldEqual((EventCount)15UL);
}
