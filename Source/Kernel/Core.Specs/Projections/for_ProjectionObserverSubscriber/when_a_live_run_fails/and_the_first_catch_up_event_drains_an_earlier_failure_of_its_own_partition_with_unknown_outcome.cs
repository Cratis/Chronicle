// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

public class and_the_first_catch_up_event_drains_an_earlier_failure_of_its_own_partition_with_unknown_outcome : given.a_run_draining_an_earlier_failure_of_its_own_partition
{
    protected override bool OutcomeUnknown => true;

    Task Because() => Deliver(ObservationOrigin.CatchUp, _event);

    [Fact] void should_fail_at_the_earlier_failed_write() => _result.FailedAt.ShouldEqual((EventSequenceNumber)4UL);
    [Fact] void should_have_no_successful_observation() => _result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
    [Fact] void should_report_both_errors() => _result.ExceptionMessages.ShouldEqual([ProjectionBulkFailures.MessageFor(_failure), _error.Message]);
}
