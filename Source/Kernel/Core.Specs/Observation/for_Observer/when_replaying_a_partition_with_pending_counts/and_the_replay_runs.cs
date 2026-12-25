// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_a_partition_with_pending_counts;

public class and_the_replay_runs : given.an_observer_with_pending_counts_for_a_partition
{
    void Establish() => ReplayJobStarts(JobId.New());

    async Task Because()
    {
        await _observer.ReplayPartition(_partition);
        await _observer.ReportHandledEvents(
            _partition,
            new Dictionary<EventTypeId, EventCount> { [_replayed.Id] = 4UL, [_other] = 3UL, [event_type.Id] = 1UL },
            JobStepId.New(),
            _heldBack);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_count_the_reported_events_once() => _stored[_replayed.Id].ShouldEqual((EventCount)4UL);
    [Fact] void should_count_the_live_event_once() => _stored[event_type.Id].ShouldEqual((EventCount)1UL);
    [Fact] void should_count_every_event_once_in_the_total() => Total.ShouldEqual((EventCount)18UL);
}
