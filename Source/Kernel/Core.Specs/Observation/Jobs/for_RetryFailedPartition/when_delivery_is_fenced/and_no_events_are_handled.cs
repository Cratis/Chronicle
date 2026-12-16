// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_delivery_is_fenced;

public class and_no_events_are_handled : given.a_retry_failed_partition_job
{
    void Establish() => _stateStorage.State.HandleResult(
        JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(new HandleEventsForPartitionResult(EventSequenceNumber.Unavailable))),
        new JsonSerializerOptions());

    async Task Because() => await _job.Start(_request);

    [Fact] void should_not_report_recovery() => _observer.DidNotReceive().FailedPartitionRecovered(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>());
    [Fact] void should_not_report_recovery_through_the_legacy_overload() => _observer.DidNotReceive().FailedPartitionRecovered(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>());
    [Fact] void should_not_report_partial_recovery() => _observer.DidNotReceive().FailedPartitionPartiallyRecovered(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>());
    [Fact] void should_not_report_no_recovery() => _observer.DidNotReceive().FailedPartitionNotRecovered(Arg.Any<Key>(), Arg.Any<FailedPartitionId?>(), Arg.Any<Guid?>());
}
