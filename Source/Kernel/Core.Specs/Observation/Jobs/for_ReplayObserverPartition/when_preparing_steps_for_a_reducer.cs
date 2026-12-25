// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;

public class when_preparing_steps_for_a_reducer : given.a_partition_replay_job
{
    IImmutableList<JobStepDetails> _steps;

    void Establish() => _request = _request with { ObserverType = ObserverType.Reducer, OwnershipEpoch = 7 };

    async Task Because() => _steps = await _job.PrepareStepsForTesting(_request);

    [Fact] void should_ask_for_the_read_model_to_be_rebuilt() => Arguments.RebuildsReadModel.ShouldBeTrue();
    [Fact] void should_carry_the_ownership_epoch() => Arguments.OwnershipEpoch.ShouldEqual(7UL);

    HandleEventsForPartitionArguments Arguments => (HandleEventsForPartitionArguments)_steps[0].Request;
}
