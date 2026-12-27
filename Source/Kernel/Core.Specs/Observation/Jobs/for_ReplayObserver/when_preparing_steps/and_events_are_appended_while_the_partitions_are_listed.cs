// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_preparing_steps;

/// <summary>
/// The steps finish at different times, so they must all end at an event that was there before any partition was listed.
/// </summary>
public class and_events_are_appended_while_the_partitions_are_listed : given.a_replay_observer_job
{
    IImmutableList<JobStepDetails> _steps;

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reactor };
        _lastEvent = 9UL;
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ =>
        {
            _lastEvent = 12UL;
            return CreateKeys((Key)"partition-1", (Key)"partition-2");
        });
    }

    async Task Because() => _steps = await _job.PrepareStepsForTesting(_request);

    [Fact] void should_prepare_a_step_per_partition() => _steps.Count.ShouldEqual(2);
    [Fact] void should_end_every_step_at_the_event_that_was_last_before_the_listing() =>
        _steps.All(step => ((HandleEventsForPartitionArguments)step.Request).EndEventSequenceNumber == 9UL).ShouldBeTrue();
}
