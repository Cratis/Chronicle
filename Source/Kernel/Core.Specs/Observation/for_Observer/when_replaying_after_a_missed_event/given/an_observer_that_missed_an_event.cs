// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replaying_after_a_missed_event.given;

public class an_observer_that_missed_an_event : Cratis.Chronicle.Observation.for_Observer.given.an_observer_with_its_jobs
{
    protected bool _deliveredBeforeTheReplay;
    protected bool _failedBeforeTheReplay;
    protected EventSequenceNumber _lastHandledBeforeTheReplay;
    protected EventSequenceNumber _nextBeforeTheReplay;

    async Task Establish()
    {
        _events.Append(42, partition.Value.ToString()!);
        _events.Append(43, partition.Value.ToString()!);

        // This is the state the previous version left behind: a retry that started at 44 before that event existed read nothing,
        // and reported 44 as handled. The event stored there afterwards was then skipped by live delivery.
        await _observer.PartitionFailed(partition, 44UL, ["earlier failure"], string.Empty, Concepts.Observation.FailureKind.Handling);
        _jobsManager.ClearReceivedCalls();
        await _observer.TryStartRecoverJobForFailedPartition(partition);
        var retry = StartedRequests<RetryFailedPartitionRequest>().Single();
        await _observer.FailedPartitionRecovered(partition, 44UL, EventSequenceNumber.Unavailable, retry.EpisodeId, retry.DeferralId, retry.FromSequenceNumber, retry.RecoveryToken);
        await AppendAndDeliver(44, partition);

        _deliveredBeforeTheReplay = _receivedByHealthyClient.Contains(44UL);
        _failedBeforeTheReplay = IsFailed(partition);
        _lastHandledBeforeTheReplay = _stateStorage.State.LastHandledEventSequenceNumber;
        _nextBeforeTheReplay = _stateStorage.State.NextEventSequenceNumber;

        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
    }
}
