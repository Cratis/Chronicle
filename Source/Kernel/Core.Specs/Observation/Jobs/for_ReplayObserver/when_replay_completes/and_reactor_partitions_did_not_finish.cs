// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Releases;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_replay_completes;

[PerFactSpecificationLifecycle]
public class and_reactor_partitions_did_not_finish : given.a_replay_observer_job
{
    static readonly Key _partition = "stopped-partition";
    JobStateWithLastHandledEvent _storedAtReport;

    void Establish()
    {
        _request = _request with { ObserverType = ObserverType.Reactor };
        _lastEvent = 12UL;
        _keyIndex.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(CreateKeys(_partition));
        _observer.When(_ => _.Replayed(Arg.Any<EventSequenceNumber>(), Arg.Any<ulong?>(), Arg.Any<JobId>()))
            .Do(_ => _storedAtReport = _stateStorage.State);
    }

    async Task Complete(int incomplete, bool canList = true)
    {
        await _job.Start(_request);
        var step = (await _job.PrepareStepsForTesting(_request))[0];
        await _job.RecordStepForTesting(step.Id, JobStepResult.Failed(PerformJobStepError.CancelledWithPartialResult(new HandleEventsForPartitionResult(5UL))));
        var steps = Enumerable.Range(0, incomplete).Select(index => (JobStepState)new HandleEventsForPartitionState
        {
            Id = new(_jobId, index == 0 ? step.Id : JobStepId.New()),
            Partition = index == 0 ? _partition : $"partition-{index}",
            StartEventSequenceNumber = EventSequenceNumber.First,
            LastSuccessfullyHandledEventSequenceNumber = EventSequenceNumber.Unavailable,
            Status = JobStepStatus.Stopped
        }).ToImmutableList();
        _jobStepStorage.GetForJob(Arg.Any<JobId>(), Arg.Any<JobStepStatus[]>()).Returns(canList
            ? Catch<IImmutableList<JobStepState>>.Success(steps)
            : Catch<IImmutableList<JobStepState>>.Failed(new TimeoutException()));
        _stateStorage.State.Progress.TotalSteps = incomplete;
        _stateStorage.State.Progress.SuccessfulSteps = 0;
        await _job.CompleteForTesting();
        await _job.CompletionNotification;
    }

    [Fact]
    async Task should_store_where_they_stopped_before_reporting()
    {
        await Complete(1);
        _storedAtReport.IncompletePartitions.ShouldEqual(new IncompletePartition(_partition, 5UL, EventSequenceNumber.First));
        _storedAtReport.ReplayEndSequenceNumber.ShouldEqual((EventSequenceNumber)12UL);
    }

    [Theory]
    [InlineData(ReplayObserver.MaximumIncompletePartitions + 1, true)]
    [InlineData(1, false)]
    async Task should_not_report_the_replay_when_they_cannot_be_continued(int incomplete, bool canList)
    {
        (await Cratis.Specifications.Catch.Exception(() => Complete(incomplete, canList))).ShouldNotBeNull();
        _storedAtReport.ShouldBeNull();
    }

    [Fact]
    async Task should_not_hand_them_over_beside_a_server_that_can_not_continue_them()
    {
        _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ContinuedReplays, 1), (ClusterReleaseBoundary.WholeReplayEnd, 1)], 0, 0));
        (await Cratis.Specifications.Catch.Exception(() => Complete(1))).ShouldBeOfExactType<ReplayCouldNotBeEnded>();
        _storedAtReport.ShouldBeNull();
        _stateStorage.State.IncompletePartitions.ShouldBeNull();
    }
}
