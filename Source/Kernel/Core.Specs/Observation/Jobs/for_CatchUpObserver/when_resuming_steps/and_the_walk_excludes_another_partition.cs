// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_resuming_steps;

/// <summary>The first walk and the resumed walk leave different partitions to settlement.</summary>
[PerFactSpecificationLifecycle]
public class and_the_walk_excludes_another_partition : given.a_catch_up_observer_job
{
    static readonly Key _first = "first";
    static readonly Key _second = "second";

    /// <summary>Both exclusions are present before the resumed step can run and survive its success.</summary>
    /// <returns>Awaitable task.</returns>
    [Fact]
    public async Task should_keep_both_partitions_for_settlement()
    {
        _observer.GetFailedPartitionKeys().Returns(new Key[] { _first });
        await StartAndLetTheStepsCome();
        _stateStorage.State.IncompletePartitions!.Select(_ => _.Partition).ShouldEqual(new Key[] { _first });

        var step = new HandleEventsForObserverState
        {
            Id = new(_jobId, JobStepId.New()),
            Type = typeof(IHandleEventsForObserver),
            Status = JobStepStatus.Stopped,
            IsPrepared = true
        };
        _jobStepStorage.GetForJob(_jobId, Arg.Any<JobStepStatus[]>()).Returns(
            Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create<JobStepState>(step)));
        _observer.GetFailedPartitionKeys().Returns(new Key[] { _second });
        await _job.ResumeStepsForTesting();
        _stateStorage.State.IncompletePartitions!.Select(_ => _.Partition).ShouldEqual(new Key[] { _first, _second });

        _stateStorage.State.LastScannedEventSequenceNumber = 12UL;
        _stateStorage.State.Progress.SuccessfulSteps = _stateStorage.State.Progress.TotalSteps;
        await _job.CompleteForTesting();

        _stateStorage.State.IncompletePartitions!.Select(_ => _.Partition).ShouldEqual(new Key[] { _first, _second });
        await _observer.Received(1).CaughtUp(_jobId, EventSequenceNumber.Unavailable, 12UL);
    }
}
