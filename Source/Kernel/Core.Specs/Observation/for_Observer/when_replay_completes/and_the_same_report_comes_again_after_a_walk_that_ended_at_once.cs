// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using NSubstitute.Extensions;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// Routing after the replay starts a catch-up that walks every partition for event 43, and its job is gone before the observer
/// observes. Observing asks for another routing without looking for missed events, and that routing never ran because observing was
/// not saved. The next report must route the observer, or nothing catches event 43 up.
/// </summary>
public class and_the_same_report_comes_again_after_a_walk_that_ended_at_once : given.an_observer_ending_a_replay
{
    readonly List<CatchUpObserverRequest> _catchUps = [];
    Exception _firstReport;
    bool _walkAccepted;
    int _catchUpsByFirstReport;

    async Task Establish()
    {
        _eventSequence.Configure().GetTailSequenceNumber().Returns((EventSequenceNumber)43UL);
        _eventSequence.Configure().GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(Result<EventSequenceNumber, GetSequenceNumberError>.Success(43UL));
        var walk = JobId.New();
        _jobStorage.GetJob(walk).Returns(JobError.NotFound);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _catchUps.Add(call.Arg<CatchUpObserverRequest>());
            return Result<JobId, StartJobError>.Success(_catchUps.Count == 1 ? walk : JobId.New());
        });

        // The replay owns the observer until routing is saved, so the walk cannot register before the observer starts observing.
        _whenSubscribing = async () =>
        {
            if (_walkAccepted) return;
            _walkAccepted = await _observer.RegisterCatchingUpPartitions(walk, _catchUps[0].OwnershipEpoch, [], true, preparingSteps: true);
            _faultable.FailNextWriteOf(ObserverRunningState.Active, new InvalidOperationException("storage unavailable"));
        };
        _firstReport = await FailToReportEndOfReplay();
        _catchUpsByFirstReport = _catchUps.Count;
    }

    Task Because() => ReportEndOfReplay();

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_have_accepted_the_walk() => _walkAccepted.ShouldBeTrue();
    [Fact] void should_have_started_only_the_walk_during_the_first_report() => _catchUpsByFirstReport.ShouldEqual(1);
    [Fact] void should_catch_up_from_the_event_that_is_left() => _catchUps[^1].FromEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    [Fact] void should_start_another_catch_up() => _catchUps.Count.ShouldEqual(2);
    [Fact] void should_be_on_the_queue() => _isOnTheQueue.ShouldBeTrue();
    [Fact] void should_be_active() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_keep_the_position_the_replay_reached() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
