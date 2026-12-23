// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_unsubscribe_interleaving_with_catch_up : an_observer_with_controlled_persistence
{
    protected readonly grain_turns _turns = new();
    protected readonly TaskCompletionSource _leave = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource<IImmutableList<JobState>> _jobLookup = new(TaskCreationOptions.RunContinuationsAsynchronously);

    async Task Establish()
    {
        (await _observer.GetCurrentState()).ShouldBeOfExactType<Observing>();
        (await _observer.IsSubscribed()).ShouldBeTrue();
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => _jobLookup.Task, _ => Task.FromResult<IImmutableList<JobState>>([]));
        _appendedEventsQueues.Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>()).Returns(_ => _leave.Task);
        _appendedEventsQueues.ClearReceivedCalls();
    }

    protected (Task Unsubscribe, Task CaughtUp) InterleaveWithLeaving(Func<Task> unsubscribe)
    {
        var unsubscribing = _turns.Call(unsubscribe);
        _turns.RunUntilIdle();
        var caughtUp = _turns.Call(() => _observer.CaughtUp(JobId.New(), 42UL));
        _turns.RunUntilIdle();
        return (unsubscribing, caughtUp);
    }

    protected void ResumeJobLookup()
    {
        _jobLookup.SetResult([]);
        _turns.RunUntilIdle();
    }
}
