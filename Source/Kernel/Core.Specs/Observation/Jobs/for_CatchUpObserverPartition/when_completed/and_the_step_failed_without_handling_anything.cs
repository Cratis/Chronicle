// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserverPartition.when_completed;

public class and_the_step_failed_without_handling_anything : given.a_catch_up_observer_partition_job
{
    void Establish() => GivenStepResult(JobStepResult.Failed(PerformJobStepError.FailedWithPartialResult(new HandleEventsForPartitionResult(EventSequenceNumber.Unavailable), ["failed"], "trace")));

    async Task Because() => await _job.Start(_request);

    [Fact] void should_not_report_the_partition_as_caught_up() => _observer.DidNotReceiveWithAnyArgs().PartitionCaughtUp(default!, default!, default!);
}
