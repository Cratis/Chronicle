// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;
using Orleans.TestKit;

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
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_restore_the_scope_prepared_on_the_steps(bool walkingEveryPartition)
    {
        _stateStorage.State.Request = _request with { ObserverType = ObserverType.Reactor };
        JobStepState step = walkingEveryPartition
            ? new HandleEventsForObserverState()
            : new HandleEventsForPartitionState { Partition = _preparedKey };
        PersistStep(step);

        await _job.ResumeStepsForTesting();

        await _observer.Received(1).RegisterCatchingUpPartitions(
            _jobId,
            null,
            Arg.Is<IEnumerable<Key>>(keys => walkingEveryPartition ? !keys.Any() : keys.SequenceEqual(new[] { _preparedKey })),
            walkingEveryPartition,
            false);
    }

    void PersistStep(JobStepState step) => _jobStepStorage.GetForJob(_jobId, Arg.Any<JobStepStatus[]>())
        .Returns(Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create(step)));
}
