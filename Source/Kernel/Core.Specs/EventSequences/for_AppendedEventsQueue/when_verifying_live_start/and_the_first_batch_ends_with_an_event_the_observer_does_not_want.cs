// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_verifying_live_start;

/// <summary>
/// The observer is verified through its own last event, which is before the end of the batch, so its next event is checked too.
/// </summary>
public class and_the_first_batch_ends_with_an_event_the_observer_does_not_want : given.a_queue_behind_its_coordinator
{
    readonly List<ulong> _handled = [];
    int _readsForFirstBatch;
    int _readsForSecondBatch;
    int _readsForThirdBatch;

    void Establish()
    {
        _observer.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>()).Returns(callInfo =>
        {
            foreach (var @event in callInfo.Arg<IEnumerable<AppendedEvent>>())
            {
                _handled.Add(@event.Context.SequenceNumber.Value);
                ObserverIsAt(@event.Context.SequenceNumber.Value + 1);
            }

            return Task.CompletedTask;
        });
        _history = [MatchingAt(107), EventAt(108), MatchingAt(109), MatchingAt(110)];
        ObserverIsAt(106);
    }

    async Task Because()
    {
        await HandOver(MatchingAt(107), EventAt(108));
        _readsForFirstBatch = Reads();
        await HandOver(MatchingAt(109));
        _readsForSecondBatch = Reads() - _readsForFirstBatch;
        await HandOver(MatchingAt(110));
        _readsForThirdBatch = Reads() - _readsForFirstBatch - _readsForSecondBatch;
    }

    int Reads() => _events.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(_events.GetRange));

    [Fact] void should_read_for_the_first_batch() => _readsForFirstBatch.ShouldEqual(1);
    [Fact] void should_read_once_more_for_the_next_batch() => _readsForSecondBatch.ShouldEqual(1);
    [Fact] void should_not_read_after_that() => _readsForThirdBatch.ShouldEqual(0);
    [Fact] void should_deliver_every_event_it_wants_once() => _handled.ShouldContainOnly([107UL, 109UL, 110UL]);
    [Fact] void should_not_request_catch_up() => _observer.DidNotReceive().CatchUp();
}
