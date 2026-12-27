// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_watchdog_runs;

public class and_an_unsubscribed_observer_has_a_stopped_replay_job : for_Observer.given.a_replaying_observer_with_client_subscription
{
    async Task Establish()
    {
        _replayJob.Status = JobStatus.Stopped;
        await DisconnectClient();
        _jobsManager.ClearReceivedCalls();
    }

    Task Because() => _observer.RunWatchdogAsync();

    [Fact] void should_not_start_a_replay() => _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
    [Fact] void should_not_resume_the_replay() => _jobsManager.DidNotReceive().Resume(_replayJob.Id);
    [Fact] async Task should_stay_disconnected() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
    [Fact] void should_still_be_replaying_when_a_client_returns() => _stateStorage.State.IsReplaying.ShouldBeTrue();
}
