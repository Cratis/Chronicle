// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replay_ends_with_unread_events;

public class and_an_event_is_appended_after_the_replay : given.an_observer_with_an_unfinished_replay
{
    bool _startedCatchUpDuringReplay;

    async Task Establish()
    {
        OnlyUnreadPartition(20UL);
        await EndReplayAndContinue();
    }

    async Task Because()
    {
        var appended = AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _afterReplay);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), Arg.Any<EventSourceId>())
            .Returns(call => call.ArgAt<EventSequenceNumber>(0) <= _afterReplay ? _afterReplay : EventSequenceNumber.Unavailable);
        await _observer.Handle(_partlyRead, [appended with { Context = appended.Context with { EventSourceId = _partlyRead.ToString() } }]);
        _startedCatchUpDuringReplay = _jobsManager.ReceivedCalls().Any(_ => _.GetArguments().OfType<CatchUpObserverPartitionRequest>().Any());
        await LastContinuedReplayEnds(_replayEnd, handledAllEvents: true);
    }

    [Fact] void should_hold_it_back_during_the_replay() => _startedCatchUpDuringReplay.ShouldBeFalse();
    [Fact] void should_not_deliver_it_live() => _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_deliver_it_once_as_new() => CheckStartedCatchupJob(_replayEnd, _partlyRead);
    [Fact] void should_not_include_it_in_the_replay() => _continued.Single().Request.ToSequenceNumber.ShouldEqual(_replayEnd);
}
