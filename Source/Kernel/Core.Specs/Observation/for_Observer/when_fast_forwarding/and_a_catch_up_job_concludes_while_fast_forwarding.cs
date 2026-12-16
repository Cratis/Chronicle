// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_fast_forwarding;

/// <summary>
/// CaughtUp interleaves with a fast forward that is awaiting. It must not start a catch-up or repair bounded by the old tail
/// while the hold is being released: an event appended afterwards would be delivered live and by that job.
/// </summary>
public class and_a_catch_up_job_concludes_while_fast_forwarding : given.an_observer_with_subscription
{
    TaskCompletionSource<EventSequenceNumber> _tail;
    FastForwardResult _result;

    void Establish()
    {
        _stateStorage.State = _stateStorage.State with { NextEventSequenceNumber = 5UL };
        _stateStorage.State.CatchingUpPartitions.Add("partition");
        _tail = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _eventSequence.GetTailSequenceNumber().Returns(_ => _tail.Task);
    }

    async Task Because()
    {
        var fastForward = _observer.FastForward();
        var deadline = TimeSpan.FromSeconds(10);
        await _observer.CaughtUp(JobId.New(), 10UL, 10UL).WaitAsync(deadline, TimeProvider.System);
        _tail.SetResult(100UL);
        _result = await fastForward.WaitAsync(deadline, TimeProvider.System);
    }

    [Fact] void should_fast_forward() => _result.Outcome.ShouldEqual(FastForwardOutcome.FastForwarded);
    [Fact] async Task should_have_released_the_hold() => (await _observer.GetState()).CatchingUpPartitions.ShouldNotContain((Key)"partition");
    [Fact] void should_not_start_a_catch_up_job() => _jobsManager.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == "Start").ShouldEqual(0);
}
