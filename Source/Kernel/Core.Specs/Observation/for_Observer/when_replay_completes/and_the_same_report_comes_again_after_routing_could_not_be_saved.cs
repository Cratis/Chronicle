// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The position was saved, but not that the observer left the replay. The next report must bring it out of the replay.
/// </summary>
public class and_the_same_report_comes_again_after_routing_could_not_be_saved : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly JobId _replayJob = JobId.New();
    readonly given.faultable_observer_state_storage _faultable = new();
    Exception _firstReport;

    public and_the_same_report_comes_again_after_routing_could_not_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)42UL);
        await _observer.Replay();

        // Routing is stored as the unknown running state.
        _faultable.FailNextWriteOf(ObserverRunningState.Unknown, new InvalidOperationException("storage unavailable"));
        _firstReport = await Cratis.Specifications.Catch.Exception(() => _observer.Replayed(42UL, null, _replayJob));
    }

    async Task Because() => await _observer.Replayed(42UL, null, _replayJob);

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_leave_the_replaying_state() => _faultable.Persisted!.RunningState.ShouldNotEqual(ObserverRunningState.Replaying);
    [Fact] void should_keep_the_position_the_replay_reached() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    [Fact] void should_not_be_replaying() => _faultable.Persisted!.IsReplaying.ShouldBeFalse();
}
