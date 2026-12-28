// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// A replay can go on with a job that has reported before, and then its report ends that replay too.
/// </summary>
public class and_the_same_job_is_resumed_for_another_replay : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly JobId _replayJob = JobId.New();

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)42UL);
        await _observer.Replay();
        await _observer.Replayed(42UL, null, _replayJob);

        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)50UL);
        await _observer.Replay();
    }

    async Task Because() => await _observer.Replayed(50UL, null, _replayJob);

    [Fact] void should_end_the_replay() => _stateStorage.State.IsReplaying.ShouldBeFalse();
    [Fact] void should_continue_after_the_last_event_of_the_later_replay() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)51UL);
}
