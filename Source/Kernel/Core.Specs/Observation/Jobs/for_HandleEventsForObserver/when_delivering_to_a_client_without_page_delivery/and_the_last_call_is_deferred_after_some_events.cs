// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation.Reactors.Clients;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_delivering_to_a_client_without_page_delivery;

[PerFactSpecificationLifecycle]
public class and_the_last_call_is_deferred_after_some_events : given.a_client_without_page_delivery
{
    [Theory]
    [InlineData(2, "10,20", 10UL)]
    [InlineData(4, "10,20|30,40", 30UL)]
    public async Task should_checkpoint_only_the_handled_events(int eventCount, string expectedCalls, ulong handledUpTo)
    {
        _observersConfig = new Observers { BoundCallsWithoutPageDelivery = true, MaxBytesPerSubscriberCall = 5 };
        var now = DateTimeOffset.UtcNow;
        var deferral = new PartitionDeferral(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), handledUpTo + 10);
        _answer = (events, call) => call < eventCount / 2
            ? ObserverSubscriberResult.Ok(events[^1])
            : new ObserverSubscriberResult(ObserverSubscriberState.Deferred, events[0], [], string.Empty) { Deferral = deferral };
        AppendedEvent[] firstBatch = [.. Enumerable.Range(1, eventCount).Select(_ => EventOfSize((ulong)_ * 10))];
        Deliver(typeof(IReactorObserverSubscriber), firstBatch);
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns(firstBatch, [EventOfSize(100)]);

        await _jobStep.InvokePerformStep(_performState);

        CallsAsText().ShouldEqual(expectedCalls);
        await _observer.Received(1).PartitionDeferred((Key)"module", deferral);
        _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)handledUpTo);
    }
}
