// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_a_newer_replay_takes_the_claim;

public class and_it_still_holds_the_claim : given.a_running_stamped_reactor_replay
{
    async Task Because()
    {
        _observer.GetState().Returns(StateWithReplayClaim(6));
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_keep_running() => _stateStorage.State.Status.ShouldEqual(JobStatus.Running);
}
