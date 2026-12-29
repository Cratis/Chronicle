// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

public class and_the_same_job_is_about_to_resume : given.an_observer_ending_a_replay
{
    JobId? _conclusionAtResume;

    async Task Establish()
    {
        await ReportEndOfReplay();
        _conclusionAtResume = _faultable.Persisted!.LastConcludedReplayJob;
        HasOutstandingJobs(new JobState
        {
            Id = _replayJob,
            Status = JobStatus.Stopped,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Reactor, [event_type])
        });
        _jobsManager.Resume(_replayJob).Returns(_ =>
        {
            _conclusionAtResume = _faultable.Persisted!.LastConcludedReplayJob;
            return true;
        });
    }

    async Task Because() => await _observer.Replay();

    [Fact] async Task should_resume_the_same_job() => await _jobsManager.Received(1).Resume(_replayJob);
    [Fact] void should_have_forgotten_the_first_conclusion_before_the_job_resumes() => _conclusionAtResume.ShouldBeNull();
}
