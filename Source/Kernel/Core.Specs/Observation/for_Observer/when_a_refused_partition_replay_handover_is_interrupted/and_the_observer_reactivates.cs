// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_refused_partition_replay_handover_is_interrupted;

public class and_the_observer_reactivates : given.an_observer_with_events_held_back_during_partition_replay
{
    async Task Establish()
    {
        await InterruptHandover();
        _jobsManager.ClearReceivedCalls();
        RestoreCatchUpAdmission();
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(call => call.Arg<EventSequenceNumber>() <= _heldBackPosition ? _heldBackPosition : EventSequenceNumber.Unavailable);
    }

    async Task Because()
    {
        await Crash();
        _observer.SetSubscription(subscription);
        await _observer.TransitionTo<Routing>();
    }

    [Fact] void should_start_a_catch_up_that_covers_the_held_back_event() =>
        _jobsManager.ReceivedCalls()
            .Where(call => call.GetMethodInfo().Name == nameof(IJobsManager.Start))
            .SelectMany(call => call.GetArguments())
            .Any(argument => argument switch
            {
                CatchUpObserverPartitionRequest request => request.ObserverKey == _observerKey && request.Key == _partition &&
                    request.FromSequenceNumber.IsActualValue && request.FromSequenceNumber <= _heldBackPosition && request.EventTypes.Contains(event_type),
                CatchUpObserverRequest request => request.ObserverKey == _observerKey && request.FromEventSequenceNumber.IsActualValue &&
                    request.FromEventSequenceNumber <= _heldBackPosition && request.EventTypes.Contains(event_type),
                _ => false
            }).ShouldBeTrue();
}
