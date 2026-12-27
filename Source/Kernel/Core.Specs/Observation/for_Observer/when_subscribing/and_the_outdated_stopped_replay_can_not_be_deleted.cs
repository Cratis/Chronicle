// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

public class and_the_outdated_stopped_replay_can_not_be_deleted : given.a_replaying_observer_with_client_subscription
{
    static readonly EventType _added = new("added-while-stopped", EventTypeGeneration.First);

    async Task Establish()
    {
        _replayJob.Status = JobStatus.Stopped;
        await DisconnectClient();
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reactor, [event_type, _added], SiloAddress.Zero, _connectedClient);

        // The removal the delete began concludes later and reports the replay as cancelled.
        await _observer.ReplayCancelled(null, _replayJob.Id);
    }

    [Fact] void should_not_resume_the_outdated_replay() => _jobsManager.DidNotReceive().Resume(_replayJob.Id);
    [Fact] void should_not_start_a_replay_beside_it() => _jobsManager.DidNotReceive().Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
    [Fact] void should_still_owe_the_replay() => _stateStorage.State.IsReplaying.ShouldBeTrue();
}
