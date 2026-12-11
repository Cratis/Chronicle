// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_a_newer_replay_takes_the_claim;

public class and_the_replacement_check_runs : given.a_running_stamped_reactor_replay
{
    async Task Because()
    {
        _observer.GetState().Returns(StateWithReplayClaim(7));
        await _job.CheckForReplacementForTesting();
    }

    [Fact] void should_stop_the_job() => _stateStorage.State.Status.ShouldEqual(JobStatus.Stopped);
}
