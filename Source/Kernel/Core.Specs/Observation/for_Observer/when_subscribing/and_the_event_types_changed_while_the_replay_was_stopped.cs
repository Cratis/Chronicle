// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

/// <summary>
/// The client disconnected during a full replay and the replay was stopped. The client returns and wants one more event type.
/// </summary>
public class and_the_event_types_changed_while_the_replay_was_stopped : given.a_replaying_observer_with_client_subscription
{
    static readonly EventType _added = new("added-while-stopped", EventTypeGeneration.First);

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

    Task Because() => _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [event_type, _added], SiloAddress.Zero, _connectedClient);

    [Fact] async Task should_return_to_replay() => (await _observer.GetCurrentState()).ShouldBeOfExactType<Replay>();
    [Fact] void should_start_a_replay_that_reads_the_added_event_type() => _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Is<ReplayObserverRequest>(_ => _.EventTypes.Contains(_added)));
    [Fact] void should_not_resume_the_stopped_replay() => _jobsManager.DidNotReceive().Resume(_replayJob.Id);
}
