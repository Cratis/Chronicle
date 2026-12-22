// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_delivering_to_a_client_without_page_delivery;

public class and_releasing_the_events_fails_once : given.a_client_without_page_delivery
{
    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 };
        var releases = 0;
        _eventCompliance
            .Release(Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<IDictionary<EventType, EventTypeSchema>>())
            .Returns<Task<AppendedEvent[]>>(call => releases++ == 0
                ? Task.FromException<AppendedEvent[]>(new InvalidOperationException("Release failed"))
                : Task.FromResult(call.Arg<IEnumerable<AppendedEvent>>().ToArray()));
        Deliver(typeof(IReactorObserverSubscriber), Enumerable.Range(1, 5).Select(_ => EventOfSize((ulong)_)).ToArray());
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_hand_the_batch_over_as_one_unsliced_call() => CallsAsText().ShouldEqual("1,2,3,4,5");
}
