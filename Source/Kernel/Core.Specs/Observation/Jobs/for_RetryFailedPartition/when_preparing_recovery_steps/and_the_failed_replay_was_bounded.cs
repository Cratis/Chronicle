// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_RetryFailedPartition.when_preparing_recovery_steps;

public class and_the_failed_replay_was_bounded : given.a_retry_failed_partition_job
{
    static readonly ReplayEpoch _epoch = new(Guid.Parse("aaaaaaaa-0000-0000-0000-000000000005"));
    IImmutableList<JobStepDetails> _steps;

    void Establish() => _request = _request with { ReplayEpoch = _epoch, ReplayUpTo = 42UL };

    async Task Because() => _steps = await _job.PrepareRecoverySteps(_request);

    [Fact] void should_stop_at_the_replay_bound() => ((HandleEventsForPartitionArguments)_steps[0].Request).EndEventSequenceNumber.ShouldEqual((EventSequenceNumber)42UL);
    [Fact] void should_present_the_redelivery_as_a_replay() => ((HandleEventsForPartitionArguments)_steps[0].Request).EventObservationState.ShouldEqual(EventObservationState.Replay);
}
