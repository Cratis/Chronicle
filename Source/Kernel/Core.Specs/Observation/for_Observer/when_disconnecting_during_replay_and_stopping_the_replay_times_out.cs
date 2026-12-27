// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

/// <summary>
/// Stopping the replay takes longer than the call to it may when the client of a replaying observer leaves.
/// </summary>
public class when_disconnecting_during_replay_and_stopping_the_replay_times_out : given.a_replaying_observer_with_client_subscription
{
    void Establish() => _jobsManager.Stop(_replayJob.Id).Returns(Task.FromException<Result<StopJobError>>(new TimeoutException()));

    Task Because() => DisconnectClient();

    [Fact] void should_have_tried_to_stop_the_replay() => _jobsManager.Received(1).Stop(_replayJob.Id);
    [Fact] async Task should_disconnect_the_observer() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Disconnected>();
    [Fact] async Task should_no_longer_be_subscribed() => (await _observer.IsSubscribed()).ShouldBeFalse();
}
