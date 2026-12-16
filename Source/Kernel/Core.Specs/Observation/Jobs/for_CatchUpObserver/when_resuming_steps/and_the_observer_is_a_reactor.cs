// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;
using Orleans.TestKit;
using StorageJobStepError = Cratis.Choreography.Storage.Jobs.JobStepError;

namespace Cratis.Chronicle.Observation.Jobs.for_CatchUpObserver.when_resuming_steps;

[PerFactSpecificationLifecycle]
public class and_the_observer_is_a_reactor : given.a_catch_up_observer_job
{
    static readonly Key _preparedKey = (Key)"prepared-partition";

    [Fact]
    public async Task should_not_dispatch_steps_if_the_observer_refuses_the_scope()
    {
        const ulong epoch = 3;
        _stateStorage.State.Request = _request with { ObserverType = ObserverType.Reactor, OwnershipEpoch = epoch };
        _stateStorage.State.Status = JobStatus.Stopped;
        _stateStorage.State.StatusChanges = [new() { Status = JobStatus.StartingSteps, Occurred = DateTimeOffset.UtcNow }];
        _stateStorage.State.Progress.TotalSteps = 1;
        _observer.IsSubscribed().Returns(true);
        _observer.RegisterCatchingUpPartitions(_jobId, epoch, Arg.Any<IEnumerable<Key>>(), false, false).Returns(false);
        var stepId = JobStepId.New();
        var step = Substitute.For<IHandleEventsForPartition>();
        _silo.AddProbe(_ => step);
        PersistStep(new HandleEventsForPartitionState
        {
            Id = new(_jobId, stepId),
            Type = typeof(IHandleEventsForPartition),
            Status = JobStepStatus.Stopped,
            Partition = _preparedKey
        });

        var result = await _job.Resume();

        result.IsSuccess.ShouldBeFalse();
        _stateStorage.State.Status.ShouldEqual(JobStatus.Stopped);
        step.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(true, true)]
    public async Task should_restore_the_scope_prepared_on_the_steps(bool walkingEveryPartition, bool listsOnlyStepMetadata)
    {
        _stateStorage.State.Request = _request with { ObserverType = ObserverType.Reactor };
        var stepId = JobStepId.New();
        JobStepState step = walkingEveryPartition
            ? new HandleEventsForObserverState()
            : new HandleEventsForPartitionState { Partition = _preparedKey };
        step.Id = new(_jobId, stepId);
        step.Type = walkingEveryPartition ? typeof(IHandleEventsForObserver) : typeof(IHandleEventsForPartition);
        step.Status = JobStepStatus.Running;
        step.IsPrepared = true;

        // SQL lists step metadata, but the typed read used by the actual step still has the partition.
        PersistStep(listsOnlyStepMetadata
            ? new JobStepState { Id = step.Id, Type = step.Type, Status = step.Status, IsPrepared = true }
            : step);
        if (step is HandleEventsForPartitionState partition)
        {
            _jobStepStorage.Read<HandleEventsForPartitionState>(_jobId, stepId)
                .Returns(Catch<HandleEventsForPartitionState, StorageJobStepError>.Success(partition));
        }

        await _job.ResumeStepsForTesting();

        await _observer.Received(1).RegisterCatchingUpPartitions(
            _jobId,
            null,
            Arg.Is<IEnumerable<Key>>(keys => walkingEveryPartition ? !keys.Any() : keys.SequenceEqual(new[] { _preparedKey })),
            walkingEveryPartition,
            false);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_register_a_partial_scope_if_a_partition_cannot_be_restored(bool knownStepType)
    {
        _stateStorage.State.Request = _request with { ObserverType = ObserverType.Reactor };
        var stepId = JobStepId.New();
        PersistStep(
            new HandleEventsForPartitionState { Partition = _preparedKey },
            new JobStepState
            {
                Id = new(_jobId, stepId),
                Type = knownStepType ? (JobStepType)typeof(IHandleEventsForPartition) : JobStepType.NotSet,
                Status = JobStepStatus.Running,
                IsPrepared = true
            });
        _jobStepStorage.Read<HandleEventsForPartitionState>(_jobId, stepId)
            .Returns((Catch<HandleEventsForPartitionState, StorageJobStepError>)StorageJobStepError.NotFound);

        await Assert.ThrowsAsync<InvalidOperationException>(_job.ResumeStepsForTesting);

        await _observer.DidNotReceiveWithAnyArgs().RegisterCatchingUpPartitions(default!, default, default!);
    }

    void PersistStep(params JobStepState[] steps) => _jobStepStorage.GetForJob(_jobId, Arg.Any<JobStepStatus[]>())
        .Returns(Catch<IImmutableList<JobStepState>>.Success(steps.ToImmutableList()));
}
