// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_acknowledging_a_saved_future_throws : given.a_run_with_a_failing_future_acknowledgement
{
    void Establish() => DrainFailures(_event.Context.SequenceNumber, new FailedPartition(_otherPartition, 7UL));

    Task Because() => Deliver(ObservationOrigin.Live, _previousEvent, _event);

    [Fact] async Task should_record_the_drained_failure_at_its_own_event() =>
        await _observer.Received(1).PartitionFailed(_otherPartition, (EventSequenceNumber)7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);

    [Fact] async Task should_not_report_the_previous_events_failure_again() =>
        await _observer.Received(1).PartitionFailed(_previouslyReportedPartition, (EventSequenceNumber)5UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);

    [Fact] void should_keep_the_last_successful_event() => _result.LastSuccessfulObservation.ShouldEqual(_previousEvent.Context.SequenceNumber);
    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_keep_the_original_error() => _result.ExceptionMessages.ShouldEqual([_error.Message]);
    [Fact] void should_keep_the_original_stack_trace() => _result.ExceptionStackTrace.ShouldEqual(_error.StackTrace);
}
