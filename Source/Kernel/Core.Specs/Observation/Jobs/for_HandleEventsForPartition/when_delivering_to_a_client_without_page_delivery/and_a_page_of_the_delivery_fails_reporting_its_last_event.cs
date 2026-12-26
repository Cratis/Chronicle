// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reactors;
using Cratis.Chronicle.Observation.Reactors.Clients;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

/// <summary>
/// The step hands the whole batch to the real subscriber, which splits it into pages of two.
/// </summary>
public class and_a_page_of_the_delivery_fails_reporting_its_last_event : given.a_client_without_page_delivery
{
    void Establish()
    {
        var mediator = Substitute.For<IReactorMediator>();
        mediator.GetPageDelivery(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>())
            .Returns(new PageDeliveryDefinition(MaxEventsPerPage: 2));
        mediator.When(_ => _.OnNext(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<TaskCompletionSource<ObserverSubscriberResult>>(), Arg.Any<TimeSpan?>(), Arg.Any<ObservationOrigin>()))
            .Do(call => call.Arg<TaskCompletionSource<ObserverSubscriberResult>>().SetResult(
                ObserverSubscriberResult.Failed(call.Arg<IEnumerable<AppendedEvent>>().Last().Context.SequenceNumber, "Handler failed")));
        var reactor = new ReactorObserverSubscriber(mediator, NullLogger<ReactorObserverSubscriber>.Instance);
        var context = new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" });
        _answer = (events, _) => reactor.OnNext("some-partition", [.. events.Select(sequenceNumber => EventOfSize(sequenceNumber))], context);
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(42), EventOfSize(43), EventOfSize(44), EventOfSize(45));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_the_failure_at_the_failed_event() => _observer.Received(1).PartitionFailed(
        Arg.Any<Key>(), (EventSequenceNumber)43UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling, Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>(), Arg.Any<WebhookDeliveryFailurePolicy>());
}
