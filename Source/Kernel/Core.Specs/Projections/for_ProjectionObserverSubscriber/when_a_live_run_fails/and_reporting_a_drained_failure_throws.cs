// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_reporting_a_drained_failure_throws : given.a_run_with_a_failing_future_acknowledgement
{
    static readonly Key _thirdPartition = (Key)"third-partition";

    void Establish()
    {
        DrainFailures(_event.Context.SequenceNumber, new(_otherPartition, 7UL), new(_thirdPartition, 8UL));
        _observer.PartitionFailed(_otherPartition, (EventSequenceNumber)7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling)
            .Returns(Task.FromException(new InvalidOperationException("observer unavailable")));
    }

    Task Because() => Deliver(ObservationOrigin.Live, _event);

    [Fact] async Task should_attempt_to_report_the_first_failure_once() =>
        await _observer.Received(1).PartitionFailed(_otherPartition, (EventSequenceNumber)7UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);

    [Fact] async Task should_still_report_the_next_partition() =>
        await _observer.Received(1).PartitionFailed(_thirdPartition, (EventSequenceNumber)8UL, Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);

    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);
    [Fact] void should_return_only_the_report_that_threw() =>
        _sink.Received(1).ReturnFailures(Arg.Any<ProjectionId>(),
            Arg.Is<IEnumerable<Storage.Sinks.FailedPartition>>(failures => failures.Count() == 1 && failures.Single().EventSourceId == _otherPartition));
    [Fact] void should_keep_the_original_error() => _result.ExceptionMessages.ShouldEqual([_error.Message]);
}
