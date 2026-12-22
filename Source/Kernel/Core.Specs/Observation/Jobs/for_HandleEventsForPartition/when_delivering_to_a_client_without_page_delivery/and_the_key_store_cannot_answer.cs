// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation.Reactors.Clients;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_the_key_store_cannot_answer : given.a_client_without_page_delivery
{
    void Establish()
    {
        _eventCompliance.ReleaseForDelivery(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .ThrowsAsync(new ProtectedContentUnavailable("my-event", 1UL));
        Deliver(typeof(IReactorObserverSubscriber), EventOfSize(1));
    }

    Task Because() => _jobStep.InvokePerformStep(_performState);

    [Fact] void should_deliver_nothing() => _calls.ShouldBeEmpty();
    [Fact] void should_report_the_partition_as_waiting_for_the_key_store() => _observer.ReceivedCalls().Any(call => call.GetArguments().Contains(FailureKind.ProtectedContentUnavailable)).ShouldBeTrue();
}
