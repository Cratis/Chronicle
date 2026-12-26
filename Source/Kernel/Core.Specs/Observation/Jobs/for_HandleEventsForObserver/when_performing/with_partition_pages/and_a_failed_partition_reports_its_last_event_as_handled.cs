// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_partition_pages;

public class and_a_failed_partition_reports_its_last_event_as_handled : given.a_partition_page_job_step
{
    readonly List<HandledEventsReport> _reports = [];

    void Establish()
    {
        _pageSubscriber.OnNextPartitions(Arg.Any<IReadOnlyList<ObserverPartitionBatch>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(new ObserverPageResult(new Dictionary<Key, ObserverSubscriberResult>
            {
                [(Key)"module"] = ObserverSubscriberResult.Failed(3UL, "boom"),
                [(Key)"feature"] = ObserverSubscriberResult.Ok(2UL)
            }));
        _observer.When(_ => _.ReportHandledEventsBatch(Arg.Any<JobStepId>(), Arg.Any<IReadOnlyList<HandledEventsReport>>()))
            .Do(call => _reports.AddRange(call.Arg<IReadOnlyList<HandledEventsReport>>()));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);

    [Fact] void should_record_the_failure_at_that_event() => _observer.Received(1).PartitionFailed((Key)"module", (EventSequenceNumber)3UL, Arg.Any<IEnumerable<string>>(), Arg.Any<string>(), FailureKind.Handling);
    [Fact] void should_report_only_the_event_before_it_as_handled() => _reports.Single(_ => _.Partition == (Key)"module").HandledUpTo.ShouldEqual(new EventSequenceNumber(1));
    [Fact] void should_count_only_the_event_before_it() => _reports.Single(_ => _.Partition == (Key)"module").Counts.Values.Single().ShouldEqual((EventCount)1UL);
    [Fact] void should_still_report_the_partition_that_succeeded() => _reports.Single(_ => _.Partition == (Key)"feature").HandledUpTo.ShouldEqual(new EventSequenceNumber(2));
}
