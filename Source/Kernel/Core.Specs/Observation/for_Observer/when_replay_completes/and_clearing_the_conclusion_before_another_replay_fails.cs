// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

public class and_clearing_the_conclusion_before_another_replay_fails : given.an_observer_ending_a_replay
{
    JobId _requestResult;
    JobId? _conclusionAfterFailure;
    JobId? _conclusionWhenStarted;
    int _starts;
    int _startsBeforeWatchdog;

    async Task Establish()
    {
        await ReportEndOfReplay();
        var nextJob = JobId.New();
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(_ =>
        {
            _starts++;
            _conclusionWhenStarted = _faultable.Persisted!.LastConcludedReplayJob;
            return Result<JobId, StartJobError>.Success(nextJob);
        });
        _faultable.FailNextWriteOf(ObserverRunningState.Replaying, new IOException("The replay marker could not be cleared"));
    }

    async Task Because()
    {
        _requestResult = await _observer.Replay();
        _conclusionAfterFailure = _faultable.Persisted!.LastConcludedReplayJob;
        _startsBeforeWatchdog = _starts;
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_not_report_a_job_has_started() => _requestResult.ShouldEqual(JobId.NotSet);
    [Fact] void should_not_start_before_the_watchdog_recovers() => _startsBeforeWatchdog.ShouldEqual(0);
    [Fact] void should_keep_the_conclusion_after_the_failed_clear() => _conclusionAfterFailure.ShouldEqual(_replayJob);
    [Fact] void should_start_one_replay_after_recovery() => _starts.ShouldEqual(1);
    [Fact] void should_durably_clear_the_conclusion_before_starting() => _conclusionWhenStarted.ShouldBeNull();
}
