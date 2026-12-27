// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Sinks;
using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_a_buffered_write_before_it_failed : given.a_run_failing_at_its_third_event
{
    void Establish() => _cachedPipeline.FlushBulk().Returns(new BulkFlushResult(null,
    [
        new FailedPartition(_otherPartition, 7UL) { IsRefusalOnly = true },
        new FailedPartition(_partition, 2UL) { Reason = "write refused", IsRefusalOnly = true }
    ]));

    Task Because() => Deliver();

    [Fact] void should_fail_at_the_failed_write() => _result.FailedAt.ShouldEqual((EventSequenceNumber)2UL);
    [Fact] void should_name_the_partition() => _result.FailedPartition.ShouldEqual(_partition);
    [Fact] void should_only_count_events_before_the_failed_write() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_report_the_failed_write() => _result.ExceptionMessages.ShouldContain($"Bulk operation failed for partition {_partition}: write refused");
    [Fact] void should_keep_the_original_error() => _result.ExceptionMessages.ShouldContain("boom");
    [Fact] void should_not_treat_the_handler_failure_as_a_refusal() => _result.IsRefusalOnly.ShouldBeFalse();

    [Fact] async Task should_report_the_other_partition_as_refused() => await _observer.Received(1).PartitionFailed(
        _otherPartition,
        (EventSequenceNumber)7UL,
        Arg.Any<IEnumerable<string>>(),
        string.Empty,
        FailureKind.Handling,
        null,
        null,
        Arg.Is<PartitionFailureContext>(context => context.IsRefusalOnly));
}
