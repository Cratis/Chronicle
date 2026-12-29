// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_and_the_last_replay_failed : given.an_observer_with_subscription
{
    static readonly JobId _failedReplay = JobId.New();
    static readonly JobId _newReplay = JobId.New();
    JobId _result = JobId.NotSet;

    async Task Establish()
    {
        _jobsManager
            .Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_failedReplay)), Task.FromResult(Result<JobId, StartJobError>.Success(_newReplay)));
        await _observer.Replay();
        _jobStorage.GetJob(_failedReplay).Returns(Task.FromResult<Catch<JobState, Cratis.Choreography.Storage.Jobs.JobError>>(new JobState { Id = _failedReplay, Status = JobStatus.Failed }));
    }

    async Task Because() => _result = await _observer.Replay();

    [Fact] void should_return_the_new_replay_job() => _result.ShouldEqual(_newReplay);
    [Fact] void should_still_be_replaying() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Replaying);
}
