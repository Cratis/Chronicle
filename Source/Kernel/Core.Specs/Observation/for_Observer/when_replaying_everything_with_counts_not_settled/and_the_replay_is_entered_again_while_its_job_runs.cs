// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_everything_with_counts_not_settled;

public class and_the_replay_is_entered_again_while_its_job_runs : given.an_observer_with_pending_counts_for_a_partition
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
        await _observer.TransitionTo<Routing>();
        await _observer.RunWatchdogAsync();
    }

    [Fact] async Task should_not_start_another_replay() => await _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
    [Fact] void should_keep_the_counts_the_running_job_reported() => _stored[_replayed.Id].ShouldEqual((EventCount)4UL);
    [Fact] void should_keep_what_the_running_job_reported_in_the_total() => Total.ShouldEqual((EventCount)8UL);
}
