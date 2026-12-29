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

namespace Cratis.Chronicle.Observation.for_Observer.when_handling;

/// <summary>
/// A client answered 4294967295 for "nothing was handled" (Cratis/Chronicle#7190). Neither the failed event nor the events
/// of other partitions that follow may be taken as handled.
/// </summary>
public class and_a_reactor_client_fails_and_reports_an_event_it_was_not_sent : given.an_observer_with_subscription_for_specific_event_type
{
    readonly List<Key> _deliveredPartitions = [];

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 42UL, LastHandledEventSequenceNumber = 41UL };

        var mediator = Substitute.For<IReactorMediator>();
        mediator.When(_ => _.OnNext(Arg.Any<ReactorId>(), Arg.Any<ConnectionId>(), Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<TaskCompletionSource<ObserverSubscriberResult>>(), Arg.Any<TimeSpan?>(), Arg.Any<ObservationOrigin>()))
            .Do(call =>
            {
                var partition = call.Arg<Key>();
                _deliveredPartitions.Add(partition);
                call.Arg<TaskCompletionSource<ObserverSubscriberResult>>().SetResult(partition == (Key)"P"
                    ? ObserverSubscriberResult.Failed(uint.MaxValue, "Handler failed")
                    : ObserverSubscriberResult.Ok(43UL));
            });
        var reactor = new ReactorObserverSubscriber(mediator, NullLogger<ReactorObserverSubscriber>.Instance);
        var context = new ObserverSubscriberContext(new ConnectedClient { ConnectionId = "A" });
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call => reactor.OnNext(call.Arg<Key>(), call.Arg<IEnumerable<AppendedEvent>>(), context));
    }

    async Task Because()
    {
        await _observer.Handle("P", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);
        await _observer.Handle("Q", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)]);
    }

    [Fact] void should_record_the_failure_at_the_delivered_event() => _failedPartitionsState.Partitions.Single().LastAttempt.SequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_deliver_the_event_of_the_other_partition() => _deliveredPartitions.ShouldContainOnly((Key)"P", (Key)"Q");
    [Fact] void should_have_handled_the_event_of_the_other_partition_last() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
