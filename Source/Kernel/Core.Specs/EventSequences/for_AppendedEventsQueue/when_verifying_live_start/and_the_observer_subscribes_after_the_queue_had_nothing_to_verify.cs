// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_verifying_live_start;

/// <summary>
/// The coordinator does not ask a queue without subscriptions to verify. A subscription that arrives between that answer and
/// the batch proves its own live start, so it does not depend on having been told.
/// </summary>
public class and_the_observer_subscribes_after_the_queue_had_nothing_to_verify : given.a_queue_behind_its_coordinator
{
    IAppendedEventsQueue _emptyQueue;

    async Task Establish()
    {
        await _queue.Unsubscribe(_observerKey);
        _emptyQueue = Substitute.For<IAppendedEventsQueue>();
        _emptyQueue.GetSubscriptions().Returns(async _ =>
        {
            await _queue.Subscribe(_observerKey, [_eventType], LiveFilters);
            return (IReadOnlyList<AppendedEventsQueueObserverSubscription>)[];
        });
        _emptyQueue.Enqueue(Arg.Any<IEnumerable<AppendedEvent>>()).Returns(callInfo => _queue.Enqueue(callInfo.Arg<IEnumerable<AppendedEvent>>()));
        await StartCoordinatorAgain(_emptyQueue);

        ObserverIsAt(106);
        _history = [MatchingAt(106), MatchingAt(107)];
    }

    async Task Because() => await HandOver(MatchingAt(107));

    [Fact] async Task should_not_tell_the_queue_to_verify() => await _emptyQueue.DidNotReceive().VerifyLiveDeliveryThrough(Arg.Any<EventSequenceNumber>());
    [Fact] void should_not_deliver_past_the_missing_event() => _handledEvents.ShouldEqual(0);
    [Fact] void should_request_catch_up() => _observer.Received(1).CatchUp();
}
