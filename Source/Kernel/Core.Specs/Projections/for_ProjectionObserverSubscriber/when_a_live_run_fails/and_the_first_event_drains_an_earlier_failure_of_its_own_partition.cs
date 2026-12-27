// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;

using FailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails;

[PerFactSpecificationLifecycle]
public class and_the_first_event_drains_an_earlier_failure_of_its_own_partition : given.a_run_with_a_failing_future_acknowledgement
{
    [Theory]
    [InlineData(ObservationOrigin.Live, false)]
    [InlineData(ObservationOrigin.CatchUp, true)]
    public async Task should_retry_from_the_earlier_failed_write_with_both_errors(ObservationOrigin origin, bool outcomeUnknown)
    {
        var failure = new FailedPartition(_partition, 4UL) { OutcomeUnknown = outcomeUnknown, Reason = "write rejected" };
        DrainFailures(_event.Context.SequenceNumber, failure);

        var result = await _subscriber.OnNext(_partition, [_event], new(null) { Origin = origin });

        result.FailedAt.ShouldEqual((EventSequenceNumber)4UL);
        result.LastSuccessfulObservation.ShouldEqual(EventSequenceNumber.Unavailable);
        result.ExceptionMessages.ShouldEqual([ProjectionBulkFailures.MessageFor(failure), _error.Message]);
    }
}
