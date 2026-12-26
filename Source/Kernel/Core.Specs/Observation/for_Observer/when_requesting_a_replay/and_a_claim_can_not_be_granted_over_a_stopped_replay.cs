// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

/// <summary>
/// An unreadable claim keeps new claims from being granted, so the stopped job still holds the current one.
/// </summary>
public class and_a_claim_can_not_be_granted_over_a_stopped_replay : given.an_unsubscribed_projection
{
    static readonly JobId _stoppedJob = JobId.New();
    ReplayRequestOutcome _outcome;
    bool _waitingAfterCancellationReport;

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            IsReplaying = true,
            NextEventSequenceNumber = 10UL,
            ObserverWideClaim = new(ClaimHolderKind.ObserverReplay, _stoppedJob, new ClaimEpoch(1UL), 10UL, []),
            PartitionClaims = [new(null!, ClaimHolderKind.PartitionCatchUp, null, new(2UL), 10UL, [])],
            OwnershipRevision = new(2UL)
        };
        await Crash();
        HasOutstandingJobs(new JobState
        {
            Id = _stoppedJob,
            Status = JobStatus.Stopped,
            Progress = new() { TotalSteps = 10, SuccessfulSteps = 4 },
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown]) { OwnershipEpoch = 1UL }
        });
    }

    async Task Because()
    {
        _outcome = await _observer.RequestReplay();
        await _observer.ReplayCancelled(1UL, _stoppedJob);
        _waitingAfterCancellationReport = (await _observer.GetState()).IsReplaying;
        await Subscribe();
    }

    [Fact] void should_report_the_replay_as_pending() => _outcome.ShouldEqual(ReplayRequestOutcome.Pending);
    [Fact] async Task should_delete_the_stopped_replay() => await _jobsManager.Received(1).Delete(_stoppedJob);
    [Fact] void should_keep_waiting_when_the_deleted_job_reports_its_cancellation() => _waitingAfterCancellationReport.ShouldBeTrue();
    [Fact] async Task should_not_resume_the_stopped_one() => await _jobsManager.DidNotReceive().Resume(_stoppedJob);
}
