// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForPartition.when_performing;

public class and_a_write_from_an_earlier_batch_fails : given.a_performing_job_step
{
    void Establish()
    {
        _eventCursor.Current.Returns([AppendedEvent.EmptyWithEventSequenceNumber(42)]);
        _observerSubscriber
            .OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "refused") with
            {
                FailedPartition = (Key)"some-partition",
                FailedAt = 40UL,
                IsRefusalOnly = true
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] async Task should_report_the_refusal_at_the_event_whose_write_failed() => await _observer.Received(1).PartitionFailed(
        (Key)"some-partition",
        (EventSequenceNumber)40UL,
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        FailureKind.Handling,
        null,
        null,
        Arg.Is<PartitionFailureContext>(context => context.IsRefusalOnly));
}
