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

    async Task Because() => _outcome = await _observer.RequestReplay();

    [Fact] void should_refuse_the_replay() => _outcome.ShouldEqual(ReplayRequestOutcome.Refused);
    [Fact] async Task should_keep_the_stopped_replay() => await _jobsManager.DidNotReceive().Delete(_stoppedJob);
}
