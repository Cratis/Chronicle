// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserverPartition.when_completed;

public class and_there_was_nothing_to_read : given.a_catch_up_observer_partition_job
{
    void Establish() => GivenStepResult(JobStepResult.Succeeded(new HandleEventsForPartitionResult(EventSequenceNumber.Unavailable)));

    async Task Because() => await _job.Start(_request);

    [Fact] async Task should_report_the_partition_as_caught_up_to_where_it_started() => await _observer.Received(1).PartitionCaughtUp((Key)"some-partition", EventSequenceNumber.Unavailable, (EventSequenceNumber)42UL);
}
