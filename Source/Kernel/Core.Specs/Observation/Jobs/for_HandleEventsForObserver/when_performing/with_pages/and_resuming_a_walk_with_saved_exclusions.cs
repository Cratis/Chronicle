// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.when_performing.with_pages;

/// <summary>A resumed step reads after the observer has stopped reporting the partition as failed.</summary>
public class and_resuming_a_walk_with_saved_exclusions : given.a_page_job_step
{
    /// <summary>The walk still leaves those events to partition settlement.</summary>
    [Fact]
    public void should_not_deliver_the_saved_partition() =>
        _pages.SelectMany(_ => _).Select(_ => _.Context.SequenceNumber.Value).ShouldEqual(new ulong[] { 2UL });

    void Establish()
    {
        var jobId = JobId.New();
        _performState.Id = new(jobId, JobStepId.New());
        _performState.SkipFailedPartitions = true;
        _observer.GetFailedPartitionKeys().Returns([]);
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(
            Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(new()
            {
                Id = jobId,
                IncompletePartitions = [new((Key)"module", EventSequenceNumber.Unavailable, 1UL)]
            }));
    }

    async Task Because() => await _jobStep.InvokePerformStep(_performState);
}
