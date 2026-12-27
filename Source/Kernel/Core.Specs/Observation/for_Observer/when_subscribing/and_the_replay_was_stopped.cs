// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

/// <summary>
/// The client disconnected during a full replay and the replay was stopped. The client returns with the same event types.
/// </summary>
public class and_the_replay_was_stopped : given.a_replaying_observer_with_client_subscription
{
    async Task Establish()
    {
        _replayJob.Status = JobStatus.Stopped;
        _replayJob.Progress = new() { TotalSteps = 2 };
        _replayJob.StatusChanges = [new() { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }];
        HasOutstandingJobs(_replayJob);
        _jobsManager.Resume(_replayJob.Id).Returns(true);
        await DisconnectClient();
        _jobsManager.ClearReceivedCalls();
    }

    Task Because() => _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _connectedClient);

    [Fact] async Task should_return_to_replay() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Replay>();
    [Fact] void should_resume_the_stopped_replay() => _jobsManager.Received(1).Resume(_replayJob.Id);
    [Fact] void should_not_start_another_replay() => _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
