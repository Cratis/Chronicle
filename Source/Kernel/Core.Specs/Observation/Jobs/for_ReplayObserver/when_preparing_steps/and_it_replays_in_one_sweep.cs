// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_preparing_steps;

public class and_it_replays_in_one_sweep : given.a_replay_observer_job
{
    IImmutableList<JobStepDetails> _steps;

    async Task Because() => _steps = await _job.PrepareStepsForTesting(_request);

    [Fact] void should_not_record_an_end() => _stateStorage.State.ReplaysThrough.ShouldBeNull();
    [Fact] void should_read_to_the_end_of_the_sequence() => ((HandleEventsForObserverArguments)_steps[0].Request).EndEventSequenceNumber.ShouldEqual(EventSequenceNumber.Max);
}
