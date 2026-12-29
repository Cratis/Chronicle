// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catch_up_round_completes;

/// <summary>
/// The round ends at 9. Meanwhile B's event 10 is held back and C's event 11 is delivered live, which leaves the observer at 10 with
/// 11 as its last handled event. The round read everything it was to read, so it is not a catch-up without work (#7339).
/// </summary>
public class and_live_delivery_passed_the_end_of_the_round : given.an_observer_with_skip_detection
{
    const string ZeroWorkCatchUps = "chronicle-observer-zero-work-catch-ups";

    EventSequenceNumber _nextBeforeTheRoundEnds;
    EventSequenceNumber _lastHandledBeforeTheRoundEnds;

    async Task Establish()
    {
        PersistStartedPartitionCatchUps();
        _jobsManager
            .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)9UL);
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 8UL };
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => ObserverSubscriberResult.Ok(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber));
        await _observer.CatchUp();
        await _observer.RegisterCatchingUpPartitions(["A", "B"]);
        await _observer.Handle("B", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 10UL)]);
        await _observer.Handle("C", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 11UL)]);
        _nextBeforeTheRoundEnds = _stateStorage.State.NextEventSequenceNumber;
        _lastHandledBeforeTheRoundEnds = _stateStorage.State.LastHandledEventSequenceNumber;
    }

    async Task Because() => await _observer.CaughtUp(JobId.NotSet, 9UL, 9UL);

    [Fact] void should_wait_at_the_held_back_event_before_the_round_ends() => _nextBeforeTheRoundEnds.ShouldEqual((EventSequenceNumber)10UL);
    [Fact] void should_have_handled_the_live_event_before_the_round_ends() => _lastHandledBeforeTheRoundEnds.ShouldEqual((EventSequenceNumber)11UL);
    [Fact] void should_not_count_the_round_as_one_without_work() => _metrics.SumOf(ZeroWorkCatchUps).ShouldEqual(0);
}
