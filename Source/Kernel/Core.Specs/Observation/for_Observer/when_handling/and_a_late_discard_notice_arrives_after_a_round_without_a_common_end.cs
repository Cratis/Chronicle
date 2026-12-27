// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// An older server prepares steps without a common end. The furthest of them then says nothing about the other partitions beyond
/// the event that was last when the catch-up started, so a notice for a later event must still be repaired (#7339).
/// </summary>
public class and_a_late_discard_notice_arrives_after_a_round_without_a_common_end : given.an_observer_with_skip_detection
{
    void Establish()
    {
        PersistStartedPartitionCatchUps();
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)9UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 0UL };
    }

    async Task Because()
    {
        await _observer.CatchUp();
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)12UL);
        await _observer.CaughtUp(JobId.NotSet, 12UL, 12UL);
        await _observer.LiveDeliveriesDiscarded([new DiscardedLiveDelivery("P", 10UL, 10UL)]);
    }

    [Fact] void should_read_the_discarded_event_again() => (StartedAPartitionCatchUpFromTheEvent() || _stateStorage.State.NextEventSequenceNumber <= 10UL).ShouldBeTrue();

    bool StartedAPartitionCatchUpFromTheEvent() => _jobsManager.ReceivedCalls()
        .SelectMany(call => call.GetArguments())
        .OfType<CatchUpObserverPartitionRequest>()
        .Any(request => request.Key == (Key)"P" && request.FromSequenceNumber == 10UL);
}
