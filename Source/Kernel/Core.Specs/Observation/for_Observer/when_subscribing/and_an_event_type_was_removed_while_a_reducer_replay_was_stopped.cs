// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.when_subscribing;

public class and_an_event_type_was_removed_while_a_reducer_replay_was_stopped : given.a_replaying_observer_with_client_subscription
{
    static readonly EventType _removed = new("removed-while-stopped", EventTypeGeneration.First);

    async Task Establish()
    {
        _replayJob.Request = new ReplayObserverRequest(_observerKey, ObserverType.Reducer, [event_type, _removed]);
        _replayJob.Status = JobStatus.Stopped;
        HasOutstandingJobs(_replayJob);
        await DisconnectClient();
        _jobsManager.ClearReceivedCalls();
    }

    Task Because() => _observer.Subscribe<IClientOwnedObserverSubscriber>(ObserverType.Reducer, [event_type], SiloAddress.Zero, _connectedClient);

    [Fact] void should_delete_the_stopped_replay() => _jobsManager.Received(1).Delete(_replayJob.Id);
    [Fact] void should_not_resume_the_stopped_replay() => _jobsManager.DidNotReceive().Resume(_replayJob.Id);
    [Fact] void should_start_a_new_replay() => _jobsManager.Received(1).Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>());
}
