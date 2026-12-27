// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_one_partition_is_deferred : given.a_partition_page_job_step
{
    PartitionDeferral _deferral;

    void Establish()
    {
        var now = DateTimeOffset.UtcNow;
        _deferral = new(Guid.NewGuid(), PartitionDeferralReason.RequestedByObserver, now, now.AddMinutes(1), 2UL);
        _eventCursor.MoveNext().Returns(true, true, false);
        _eventCursor.Current.Returns(
            [CreateEvent(1UL, "module"), CreateEvent(2UL, "feature"), CreateEvent(3UL, "module")],
            [CreateEvent(4UL, "feature"), CreateEvent(5UL, "module")]);
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(call =>
            {
                var batches = call.Arg<IReadOnlyList<ObserverPartitionBatch>>();
                _pages.Add(batches);
                return new ObserverPageResult(batches.ToDictionary(_ => _.Partition, _ => _.Partition == (Key)"feature"
                    ? new ObserverSubscriberResult(ObserverSubscriberState.Deferred, EventSequenceNumber.Unavailable, [], string.Empty) { Deferral = _deferral }
                    : ObserverSubscriberResult.Ok(_.Events[^1].Context.SequenceNumber)));
            });
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_where_to_resume_the_partition() => _observer.Received(1).PartitionDeferred((Key)"feature", _deferral);
    [Fact] void should_not_send_later_events_for_the_deferred_partition() => _pages[1].Select(_ => _.Partition).ShouldContainOnly((Key)"module");
    [Fact] void should_still_count_the_events_of_the_other_partition() => _observer.Received().ReportHandledEventsBatch(Arg.Any<JobStepId>(), Arg.Is<IReadOnlyList<HandledEventsReport>>(reports => reports.Count == 1 && reports[0].Partition == (Key)"module" && reports[0].HandledUpTo == (EventSequenceNumber)5UL));
}
