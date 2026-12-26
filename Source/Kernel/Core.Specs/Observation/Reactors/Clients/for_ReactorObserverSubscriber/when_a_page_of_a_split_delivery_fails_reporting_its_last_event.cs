// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;

namespace Cratis.Chronicle.Observation.Reactors.Clients.for_ReactorObserverSubscriber;

/// <summary>
/// A failed page has at least one event that was not handled, so the last event of that page is not taken as handled,
/// even when the whole delivery goes on past it.
/// </summary>
[PerFactSpecificationLifecycle]
public class when_a_page_of_a_split_delivery_fails_reporting_its_last_event : given.a_subscriber
{
    [Theory]
    [InlineData(2, 1, 1UL)]
    [InlineData(2, 2, 3UL)]
    [InlineData(1, 2, 1UL)]
    public async Task should_report_the_event_before_the_failed_one_and_send_no_later_page(int eventsPerPage, int failingPage, ulong lastHandled)
    {
        var pagesSent = 0;
        _mediator.GetPageDelivery(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(new PageDeliveryDefinition(MaxEventsPerPage: eventsPerPage));
        _mediator.When(mediator => mediator.OnNext(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<TaskCompletionSource<ObserverSubscriberResult>>(), Arg.Any<TimeSpan?>(), Arg.Any<ObservationOrigin>()))
            .Do(call =>
            {
                var last = call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber;
                call.Arg<TaskCompletionSource<ObserverSubscriberResult>>().SetResult(++pagesSent == failingPage
                    ? ObserverSubscriberResult.Failed(last, "Handler failed")
                    : ObserverSubscriberResult.Ok(last));
            });

        var result = await _subscriber.OnNext("partition", [.. Enumerable.Range(1, 4).Select(_ => AppendedEvent.EmptyWithEventSequenceNumber((ulong)_))], _context);

        result.State.ShouldEqual(ObserverSubscriberState.Failed);
        result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)lastHandled);
        pagesSent.ShouldEqual(failingPage);
    }

    [Theory]
    [InlineData(1, ulong.MaxValue)]
    [InlineData(2, 2UL)]
    public async Task should_keep_the_earlier_pages_when_nothing_is_reported_handled(int failingPage, ulong lastHandled)
    {
        var pagesSent = 0;
        _mediator.GetPageDelivery(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(new PageDeliveryDefinition(MaxEventsPerPage: 2));
        _mediator.When(mediator => mediator.OnNext(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<TaskCompletionSource<ObserverSubscriberResult>>(), Arg.Any<TimeSpan?>(), Arg.Any<ObservationOrigin>()))
            .Do(call =>
            {
                var last = call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber;
                call.Arg<TaskCompletionSource<ObserverSubscriberResult>>().SetResult(++pagesSent == failingPage
                    ? ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "Handler failed")
                    : ObserverSubscriberResult.Ok(last));
            });

        var result = await _subscriber.OnNext("partition", [.. Enumerable.Range(1, 4).Select(_ => AppendedEvent.EmptyWithEventSequenceNumber((ulong)_))], _context);

        result.State.ShouldEqual(ObserverSubscriberState.Failed);
        result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)lastHandled);
        pagesSent.ShouldEqual(failingPage);
    }
}
