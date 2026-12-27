// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing;

public class and_a_write_from_an_earlier_run_fails : given.a_performing_job_step
{
    void Establish()
    {
        _eventCursor.Current.Returns([
            CreateEvent(1UL, "module"),
            CreateEvent(2UL, "feature"),
            CreateEvent(3UL, "module")
        ]);

        _observerSubscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var last = call.ArgAt<IEnumerable<AppendedEvent>>(1).Last().Context.SequenceNumber;
                return last == (EventSequenceNumber)3UL
                    ? ObserverSubscriberResult.Failed(EventSequenceNumber.Unavailable, "refused") with
                    {
                        FailedPartition = (Key)"module",
                        FailedAt = 1UL,
                        IsRefusalOnly = true
                    }
                    : ObserverSubscriberResult.Ok(last);
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] async Task should_report_the_refusal_at_the_event_whose_write_failed() => await _observer.Received(1).PartitionFailed(
        (Key)"module",
        (EventSequenceNumber)1UL,
        Arg.Any<IEnumerable<string>>(),
        Arg.Any<string>(),
        FailureKind.Handling,
        null,
        null,
        Arg.Is<PartitionFailureContext>(context => context.IsRefusalOnly));
}
