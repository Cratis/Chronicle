// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_the_job_stops_after_handling_one_event : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_deliver_the_event_the_job_did_not_handle(bool cancelled)
    {
        _events.Append(44, partition.Value.ToString()!);
        var progress = new HandleEventsForPartitionResult(42UL) { LastScannedEventSequenceNumber = 44UL };
        var error = cancelled
            ? PerformJobStepError.CancelledWithPartialResult(progress)
            : PerformJobStepError.FailedWithPartialResult(progress, ["failed"], string.Empty);
        await Retry(reportedResult: JobStepResult.Failed(error));
        await _observer.ClearFailedPartitions();

        await _observer.Handle(partition, [_events.At(44UL)]);

        _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(44));
    }
}
