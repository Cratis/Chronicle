// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// A report whose state was not saved was not taken, so the next one from the same job must still end the replay.
/// </summary>
public class and_the_report_comes_again_after_its_state_could_not_be_saved : given.an_observer_ending_a_replay
{
    readonly JobId _previousReplay = JobId.New();
    Exception? _firstReport;
    JobId? _concludedAfterFailure;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { LastConcludedReplayJob = _previousReplay };
        _faultable.FailNextWrite(new InvalidOperationException("storage unavailable"));
        _firstReport = await FailToReportEndOfReplay();
        _concludedAfterFailure = (await _observer.GetState()).LastConcludedReplayJob;
    }

    Task Because() => ReportEndOfReplay();

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_keep_the_identity_of_the_previously_concluded_replay() => _concludedAfterFailure.ShouldEqual(_previousReplay);
    [Fact] void should_save_the_identity_of_the_concluded_replay() => _faultable.Persisted!.LastConcludedReplayJob.ShouldEqual(_replayJob);
    [Fact] void should_save_that_the_replay_ended() => _faultable.Persisted!.IsReplaying.ShouldBeFalse();
    [Fact] void should_save_the_position_the_replay_reached() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    [Fact] void should_be_on_the_queue() => _isOnTheQueue.ShouldBeTrue();
    [Fact] void should_be_active() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
}
