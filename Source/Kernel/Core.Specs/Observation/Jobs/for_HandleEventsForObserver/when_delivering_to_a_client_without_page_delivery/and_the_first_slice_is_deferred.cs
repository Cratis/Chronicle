// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_delivering_to_a_client_without_page_delivery;

public class and_the_first_slice_is_deferred : given.a_client_without_page_delivery
{
    PartitionDeferral _deferral;

    void Establish()
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 };
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.CircuitOpen, now, now.AddMinutes(1), 2UL);
        _answer = (_, _) => new ObserverSubscriberResult(ObserverSubscriberState.Deferred, 1UL, [], string.Empty) { Deferral = _deferral };
        var firstBatch = new[] { EventOfSize(1), EventOfSize(2), EventOfSize(3) };
        Deliver(typeof(IReactorObserverSubscriber), firstBatch);
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns(firstBatch, [EventOfSize(4)]);
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_not_send_later_events_for_the_deferred_partition() => CallsAsText().ShouldEqual("1,2");

    [Fact] void should_record_where_to_resume_the_partition() => _observer.Received(1).PartitionDeferred((Key)"module", _deferral);

    [Fact]
    void should_report_only_the_handled_prefix() =>
        _observer.Received(1).ReportHandledEvents(
            (Key)"module",
            Arg.Is<IReadOnlyDictionary<EventTypeId, EventCount>>(counts => counts.Values.Single() == (EventCount)1UL),
            Arg.Any<JobStepId>(),
            (EventSequenceNumber)1UL);
}
