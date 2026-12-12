// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_preparing_steps;

/// <summary>
/// The index of a rehearsal's keys only covers its own events, not production's events it reads from production's event
/// log, so a reducer of a rehearsal is replayed in one sweep over the whole event log rather than per partition.
/// </summary>
public class and_the_observer_is_in_a_rehearsal : given.a_replay_observer_job
{
    IImmutableList<JobStepDetails> _steps;

    void Establish() => _request = _request with
    {
        ObserverType = ObserverType.Reducer,
        ObserverKey = _request.ObserverKey with { Namespace = BranchScope.ForRehearsal(_request.ObserverKey.Namespace, "Staging").ScopedNamespace }
    };

    async Task Because() => _steps = await _job.PrepareStepsForTesting(_request);

    [Fact] void should_create_one_step() => _steps.Count.ShouldEqual(1);
    [Fact] void should_use_the_ordered_observer_step() => _steps[0].Type.ShouldEqual(typeof(IHandleEventsForObserver));
    [Fact] void should_remember_that_it_was_replayed_in_one_sweep() => _stateStorage.State.ReplayedInOneSweep.ShouldBeTrue();
}
