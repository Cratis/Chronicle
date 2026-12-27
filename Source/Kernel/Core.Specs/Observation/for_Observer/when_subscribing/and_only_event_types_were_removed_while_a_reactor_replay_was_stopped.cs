// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

public class and_only_event_types_were_removed_while_a_reactor_replay_was_stopped : given.a_replaying_observer_with_client_subscription
{
    static readonly EventType _removed = new("removed-while-stopped", EventTypeGeneration.First);

    async Task Establish()
    {
        _replayJob.Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, [event_type, _removed]);
        _replayJob.Status = JobStatus.Stopped;
        _jobsManager.Resume(_replayJob.Id).Returns(true);
        await DisconnectClient();
        _jobsManager.ClearReceivedCalls();
    }

    Task Because() => _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [event_type], SiloAddress.Zero, _connectedClient);

    [Fact] void should_resume_the_stopped_replay() => _jobsManager.Received(1).Resume(_replayJob.Id);
    [Fact] void should_not_delete_the_stopped_replay() => _jobsManager.DidNotReceive().Delete(_replayJob.Id);
    [Fact] void should_not_start_another_replay() => _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
