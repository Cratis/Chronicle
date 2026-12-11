// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_replaced_replay_job_reports_back;

public class and_its_preparation_failure_comes_from_the_replacement_job : given.a_paused_replay_replaced_for_a_definition_change
{
    async Task Because() => await _observer.ReplayStepsCouldNotBePrepared(null, _replacementJob);

    [Fact] void should_quarantine_the_observer() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Quarantined);
}
