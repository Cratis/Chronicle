// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>A completed walk can report directly or be found by the observer after it restarts.</summary>
[PerFactSpecificationLifecycle]
public class and_the_observer_restarts_after_the_retry_recovers : given.a_failing_partition_during_a_catch_up_walk
{
    /// <summary>The later skipped events get an owner even though the observer lost the live skip round.</summary>
    /// <param name="reportArrives">Whether the completed job reports its scan instead of being found in storage.</param>
    /// <returns>Awaitable task.</returns>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_settle_the_saved_partition_and_keep_the_scanned_position(bool reportArrives)
    {
        await _observer.CatchUp();
        await RetrySucceeds();
        var (jobId, request) = _walks.Single();
        await _observer.RegisterCatchingUpPartitions(jobId, request.OwnershipEpoch, [], true, preparingSteps: true);
        Append(9UL, Partition);
        Append(11UL, "other");
        Append(12UL, "other");
        await Crash();
        _observer.SetSubscription(subscription);
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(
            Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(new()
            {
                Id = jobId,
                Request = request,
                Status = JobStatus.CompletedSuccessfully,
                Progress = new() { TotalSteps = 1, SuccessfulSteps = 1 },
                LastHandledEventSequenceNumber = 11UL,
                LastScannedEventSequenceNumber = 12UL,
                IncompletePartitions = [new((Key)Partition, EventSequenceNumber.Unavailable, request.FromEventSequenceNumber)]
            }));

        var claimDuringSettlement = JobId.NotSet;
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>()).Returns(call =>
        {
            claimDuringSettlement = PersistedObserverState.ObserverWideClaim?.Job ?? JobId.NotSet;
            _partitionCatchUps.Add(call.Arg<CatchUpObserverPartitionRequest>());
            return Result<JobId, StartJobError>.Success(JobId.New());
        });

        if (reportArrives)
        {
            await _observer.CaughtUp(jobId, 11UL, 12UL);
        }
        else
        {
            await _observer.RecoverTerminalCatchUp();
        }

        _partitionCatchUps.Where(_ => _.Key == (Key)Partition).Select(_ => _.FromSequenceNumber)
            .ShouldEqual(new EventSequenceNumber[] { request.FromEventSequenceNumber });
        claimDuringSettlement.ShouldEqual(jobId);
        (await _observer.GetState()).NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(13));
    }
}
