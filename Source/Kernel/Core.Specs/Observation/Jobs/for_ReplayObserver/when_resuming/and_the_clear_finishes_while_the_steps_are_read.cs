// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

/// <summary>
/// The start that owns the clear can finish it and dispatch while a resume is still reading step records from before the dispatch.
/// </summary>
[PerFactSpecificationLifecycle]
public class and_the_clear_finishes_while_the_steps_are_read : given.an_interrupted_replay
{
    [Fact]
    async Task should_not_clear_what_the_dispatched_steps_write()
    {
        await ArrangeInterruptedReplay(JobStatus.StartingSteps);
        var readsBeforeTheClear = 0;
        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>()).Returns(_ =>
        {
            if (!_stateStorage.State.ReplayTargetCleared) readsBeforeTheClear++;
            _stateStorage.State.ReplayTargetCleared = true;
            return Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(_storedSteps));
        });

        await _job.ResumeForTesting();

        readsBeforeTheClear.ShouldEqual(1);
        await _replayServiceClient.DidNotReceive().BeginReplayFor(Arg.Any<ObserverDetails>());
    }
}
