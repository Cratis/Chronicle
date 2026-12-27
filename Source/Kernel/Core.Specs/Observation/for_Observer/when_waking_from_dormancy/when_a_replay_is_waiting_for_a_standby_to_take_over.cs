// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_waking_from_dormancy;

/// <summary>
/// A replay stored while the observer had no subscriber does not keep the standby waiting: the standby takes over and the
/// replay starts.
/// </summary>
public class when_a_replay_is_waiting_for_a_standby_to_take_over : given.a_woken_observer_that_stopped_before_a_standby_took_over
{
    ObserverSubscription _subscription;

    void Establish() => _jobsManager
        .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
        .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));

    async Task Because()
    {
        await WakeAndStop(DeactivationReasonCode.ShuttingDown);
        _stateStorage.State = _stateStorage.State with { IsReplaying = true };
        await Wake();
        await FinishWake();
        _subscription = await _observer.GetSubscription();
    }

    [Fact] void should_hand_the_observer_to_the_standby() => _subscription.Targets.Select(target => target.ConnectedClient!.ConnectionId).ShouldContainOnly(_client.ConnectionId);

    [Fact]
    async Task should_start_the_waiting_replay() =>
        await _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
