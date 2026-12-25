// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_everything_with_counts_not_settled;

public class and_counts_are_pending : given.an_observer_with_pending_counts_for_a_partition
{
    void Establish() => FullReplayJobStarts();

    async Task Because()
    {
        await _observer.Replay();
        FullReplayJobIsRunning();
        await _observer.ReportHandledEvents(
            _partition,
            new Dictionary<EventTypeId, EventCount> { [_replayed.Id] = 4UL, [_other] = 3UL, [event_type.Id] = 1UL },
            JobStepId.New(),
            _heldBack);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_count_the_reported_events_once() => _stored[_replayed.Id].ShouldEqual((EventCount)4UL);
    [Fact] void should_count_the_live_event_once() => _stored[event_type.Id].ShouldEqual((EventCount)1UL);
    [Fact] void should_only_have_what_the_full_replay_handled_in_the_total() => Total.ShouldEqual((EventCount)8UL);
}
