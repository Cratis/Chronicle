// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_a_partition_recovers_around_a_catch_up;

/// <summary>The resumed job had saved the exclusion before its observer restarted.</summary>
public class and_the_walk_resumes_after_the_observer_restarts : given.a_failing_partition_during_a_catch_up_walk
{
    static readonly Key _alreadyRecovered = "already-recovered";

    async Task Because()
    {
        await StartWalk();
        var (jobId, request) = _walks.Single();
        await Crash();
        _observer.SetSubscription(subscription);
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(
            Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(new()
            {
                Id = jobId,
                Request = request,
                Status = JobStatus.Running,
                IncompletePartitions =
                [
                    new((Key)Partition, EventSequenceNumber.Unavailable, request.FromEventSequenceNumber),
                    new(_alreadyRecovered, EventSequenceNumber.Unavailable, request.FromEventSequenceNumber)
                ]
            }));
        await _observer.RegisterCatchingUpPartitions(jobId, request.OwnershipEpoch, [], true);
        await RetrySucceeds();
        _skippedByWalk = await _observer.GetFailedPartitionKeys();
        Append(9UL, Partition);
        Append(12UL, "other");
        await ConcludeWalk();
    }

    /// <summary>Both saved keys stay excluded, even when the new activation has no retry reach for one of them.</summary>
    [Fact]
    public void should_still_exclude_the_saved_partitions() =>
        _skippedByWalk.OrderBy(_ => _.ToString(), StringComparer.Ordinal).ShouldEqual(new Key[] { _alreadyRecovered, (Key)Partition });

    /// <summary>Settlement follows the position the retry reported to the new activation.</summary>
    [Fact]
    public void should_start_settlement_after_the_retry_reach() =>
        _partitionCatchUps.Where(_ => _.Key == (Key)Partition).Select(_ => _.FromSequenceNumber)
            .ShouldEqual(new EventSequenceNumber[] { 8UL });
}
