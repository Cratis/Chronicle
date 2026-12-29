// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up.given;

/// <summary>
/// The catch-up leaves the partition out because it has failed. Its retry read only the failed event, so an event of it before the
/// end of the catch-up is left. An event of another partition is stored after that end.
/// </summary>
public class a_catch_up_that_ends_at_a_fixed_event : Cratis.Chronicle.Observation.for_Observer.given.an_observer_that_runs_its_catch_ups
{
    protected static readonly EventSequenceNumber _skipped = 7UL;
    protected static readonly EventSequenceNumber _lastOfTheCatchUp = 8UL;
    protected static readonly EventSequenceNumber _afterTheEnd = 10UL;
    static readonly EventSequenceNumber _failed = 5UL;

    protected EventSequenceNumber[] _receivedByCatchUp;
    CatchUpObserverPartitionRequest _request;

    /// <summary>
    /// Runs the catch-up the recovered partition got of its own and reports it the way its job does.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task RunThePartitionsOwnCatchUp()
    {
        var progress = new JobStateWithLastHandledEvent();
        progress.HandleResult(
            await RunPartitionStep(new(_request.ObserverKey, _request.ObserverType, _request.Key, _request.FromSequenceNumber, EventSequenceNumber.Max, EventObservationState.None, _request.EventTypes)),
            new JsonSerializerOptions());
        HasOutstandingJobs();
        await _observer.PartitionCaughtUp(_request.Key, progress.LastHandledEventSequenceNumber, progress.LastScannedEventSequenceNumber, _request.OwnershipEpoch);
    }

    async Task Establish()
    {
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>()).Returns(call =>
        {
            _request = call.Arg<CatchUpObserverPartitionRequest>();
            var job = new JobState { Id = JobId.New(), Status = JobStatus.Running, Request = _request };
            HasOutstandingJobs(job);
            return Task.FromResult(Result<JobId, StartJobError>.Success(job.Id));
        });
        _events.Append(_failed.Value, partition.Value.ToString()!);
        await PartitionHasFailedAt(_failed.Value);
        _events.Append(_skipped.Value, partition.Value.ToString()!);
        _events.Append(_lastOfTheCatchUp.Value, other_partition.Value.ToString()!);
        await _observer.CatchUp();
        await PrepareStartedCatchUp();
        _events.Append(_afterTheEnd.Value, other_partition.Value.ToString()!);
        await _observer.FailedPartitionRecovered(partition, _failed, _failed);
        await RunStepOf(other_partition);
        _receivedByCatchUp = [.. _receivedByHealthyClient];
    }
}
