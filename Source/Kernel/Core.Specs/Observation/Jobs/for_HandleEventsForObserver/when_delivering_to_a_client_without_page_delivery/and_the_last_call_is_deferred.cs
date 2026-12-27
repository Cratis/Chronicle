// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_delivering_to_a_client_without_page_delivery;

[PerFactSpecificationLifecycle]
public class and_the_last_call_is_deferred : given.a_client_without_page_delivery
{
    PartitionDeferral _deferral;

    [Theory]
    [InlineData(1, "10")]
    [InlineData(2, "10|20")]
    public async Task should_record_the_deferral_and_send_nothing_more_for_the_partition(int eventCount, string expectedCalls)
    {
        DeferLastCallOf(eventCount);

        await _jobStep.InvokePerformStep(_performState);

        await _observer.Received(1).PartitionDeferred((Key)"module", _deferral);
        CallsAsText().ShouldEqual(expectedCalls);
    }

    [Fact]
    public async Task should_name_the_job_when_replaying()
    {
        DeferLastCallOf(1);
        _performState.EventObservationState = EventObservationState.Replay;
        _performState.ReplayJobId = JobId.New();

        await _jobStep.InvokePerformStep(_performState);

        await _observer.Received(1).PartitionDeferred(
            (Key)"module",
            _deferral,
            null,
            null,
            Arg.Is<PartitionFailureContext>(context => context.ReplayJobId == _performState.ReplayJobId));
    }

    void DeferLastCallOf(int eventCount)
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 2 };
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), new((ulong)eventCount * 10));
        _answer = (events, call) => call < eventCount
            ? ObserverSubscriberResult.Ok(events[^1])
            : new ObserverSubscriberResult(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = _deferral };
        AppendedEvent[] firstBatch = [.. Enumerable.Range(1, eventCount).Select(_ => EventOfSize((ulong)_ * 10))];
        Deliver(typeof(IReactorObserverSubscriber), firstBatch);
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns(firstBatch, [EventOfSize(100)]);
    }
}
