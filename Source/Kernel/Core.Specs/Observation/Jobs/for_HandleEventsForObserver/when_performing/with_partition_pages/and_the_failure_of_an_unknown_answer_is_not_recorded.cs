// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

/// <summary>
/// The observer holds a deferral from a later event and turns the failure away, so nobody recovers the unhandled event.
/// </summary>
public class and_the_failure_of_an_unknown_answer_is_not_recorded : given.a_partition_page_job_step
{
    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _observerRecordsReports = false;
        _storedFailedPartitions.Defer("feature", new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), 100UL));
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns(
            [CreateEvent(1UL, "feature"), CreateEvent(2UL, "module")],
            [CreateEvent(3UL, "module")]);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var batches = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                _pages.Add(batches);
                return new ObserverPageResult(batches.ToDictionary(_ => _.Partition, _ => _.Partition == (Key)"feature"
                    ? new ObserverSubscriberResult(ObserverSubscriberState.None, EventSequenceNumber.Unavailable, [], string.Empty)
                    : ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_not_checkpoint_past_the_unhandled_event() => _stateStorage.State.LastSuccessfullyHandledEventSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_not_deliver_the_next_page() => _pages.Count.ShouldEqual(1);
}
