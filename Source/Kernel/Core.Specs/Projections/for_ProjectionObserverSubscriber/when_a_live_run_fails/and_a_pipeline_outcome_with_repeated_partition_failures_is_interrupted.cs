// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_a_pipeline_outcome_with_repeated_partition_failures_is_interrupted : given.a_run_with_repeated_partition_failures
{
    protected override bool Interrupted => true;

    Task Because() => Deliver(ObservationOrigin.Live, _event);

    [Fact] void should_fail_the_delivery() => _result.State.ShouldEqual(ObserverSubscriberState.Failed);

    [Fact] async Task should_report_only_one_partition_failure() =>
        await _observer.Received(1).PartitionFailed(Arg.Any<Key>(), Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<string>>(), string.Empty, FailureKind.Handling);

    [Fact] async Task should_report_the_partition_at_its_earliest_failure() =>
        await _observer.Received(1).PartitionFailed(
            _failingPartition,
            _earliestFailure.EventSequenceNumber,
            Arg.Is<IEnumerable<string>>(messages => messages.SequenceEqual(new[] { ProjectionBulkFailures.MessageFor(_earliestFailure) })),
            string.Empty,
            FailureKind.Handling);
}
