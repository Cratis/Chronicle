// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_a_replay_of_the_observer_is_refused_before_the_cursor_moved : given.a_partition_waiting_for_the_observer_catch_up
{
    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        await _observer.Replay();
    }

    Task Because() => _observer.ReleaseRefusedReplay();

    [Fact] void should_release_the_partition() => _stateStorage.State.CatchingUpPartitions.ShouldBeEmpty();
}
