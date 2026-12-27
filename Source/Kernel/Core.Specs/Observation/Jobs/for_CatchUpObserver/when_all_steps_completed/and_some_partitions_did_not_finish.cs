// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;
using Orleans.TestKit;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_all_steps_completed;

[PerFactSpecificationLifecycle]
public class and_some_partitions_did_not_finish : given.a_catch_up_observer_job
{
    readonly JobStepId _stepId = JobStepId.New();

    void Establish()
    {
        _stateStorage.State.Request = _request with { ObserverType = ObserverType.Reactor };
        _stateStorage.State.Status = JobStatus.Running;
        _stateStorage.State.StatusChanges = [new() { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }];
        _stateStorage.State.Progress.TotalSteps = 1;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_job_only_if_it_has_incomplete_partitions(bool stopped)
    {
        IList<IncompletePartition>? storedAtReport = null;
        var stats = _silo.StorageStats<TestableCatchUpObserver, JobStateWithLastHandledEvent>()!;
        var writesBefore = stats.Writes;
        var writtenBeforeReport = false;
        _observer.When(observer => observer.CaughtUp(_jobId, Arg.Any<EventSequenceNumber>(), EventSequenceNumber.Unavailable))
            .Do(_ =>
            {
                storedAtReport = _stateStorage.State.IncompletePartitions;
                writtenBeforeReport = stats.Writes > writesBefore;
            });

        if (stopped)
        {
            var incomplete = new HandleEventsForPartitionState
            {
                Id = new(_jobId, _stepId),
                Partition = "incomplete",
                StartEventSequenceNumber = 4UL,
                LastSuccessfullyHandledEventSequenceNumber = 5UL,
                Status = JobStepStatus.Running
            };
            _jobStepStorage.GetForJob(_jobId, Arg.Any<JobStepStatus[]>())
                .Returns(Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create<JobStepState>(incomplete)));
            await _job.OnStepStopped(_stepId, JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(new HandleEventsForPartitionResult(8UL))));
            storedAtReport.ShouldEqual(new[] { new IncompletePartition("incomplete", 8UL, 4UL) });
        }
        else
        {
            await _job.OnStepSucceeded(_stepId, JobStepResult.Succeeded(new HandleEventsForPartitionResult(8UL)));
            storedAtReport.ShouldBeEmpty();
        }

        writtenBeforeReport.ShouldBeTrue();
        stats.Clears.ShouldEqual(stopped ? 0 : 1);
    }

    [Fact]
    public async Task should_record_that_the_walk_must_restart_instead_of_storing_more_than_ten_thousand_partitions()
    {
        _stateStorage.State.Progress.StoppedSteps = 1;
        _stateStorage.State.LastHandledEventSequenceNumber = 8UL;
        var incomplete = Enumerable.Range(0, 10_001).Select(index => (JobStepState)new HandleEventsForPartitionState
        {
            Id = new(_jobId, JobStepId.New()),
            Partition = index.ToString(),
            Status = JobStepStatus.Running
        }).ToImmutableList();
        _jobStepStorage.GetForJob(_jobId, Arg.Any<JobStepStatus[]>()).Returns(Catch<IImmutableList<JobStepState>>.Success(incomplete));

        await _job.CompleteForTesting();

        _stateStorage.State.IncompletePartitionsOverflowed.ShouldBeTrue();
        _stateStorage.State.IncompletePartitions.ShouldBeNull();
        await _observer.Received(1).CaughtUp(_jobId, EventSequenceNumber.Unavailable, EventSequenceNumber.Unavailable);
    }
}
