// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Monads;
using Orleans.Core;
using Orleans.TestKit.Storage;
using Catch = Cratis.Specifications.Catch;

namespace Cratis.Chronicle.Observation.Jobs.for_ReplayObserver.when_resuming;

[PerFactSpecificationLifecycle]
public class and_the_clear_was_not_marked : given.an_interrupted_replay
{
    readonly IStorage<JobStateWithLastHandledEvent> _heldStorage = Substitute.For<IStorage<JobStateWithLastHandledEvent>, IStorageStats>();

    /// <summary>
    /// Initializes a new instance of the <see cref="and_the_clear_was_not_marked"/> class.
    /// </summary>
    public and_the_clear_was_not_marked()
    {
        _heldStorage.State = new();
        ((IStorageStats)_heldStorage).Stats.Returns(new TestStorageStats());
        _silo.Options.StorageFactory = type => type == typeof(JobStateWithLastHandledEvent) ? _heldStorage : null!;
    }

    [Fact]
    async Task should_begin_again_and_only_dispatch_after_the_mark_is_saved()
    {
        await ArrangeInterruptedReplay(JobStatus.StartingSteps);
        var writingMark = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var markSaved = false;
        var dispatchedAfterMark = false;
        Func<Task> onWrite = () =>
        {
            if (_heldStorage.State.ReplayTargetCleared)
            {
                writingMark.TrySetResult();
                return write.Task;
            }
            return Task.CompletedTask;
        };
        _heldStorage.WriteStateAsync().Returns(_ => onWrite());
        _step.Start(Arg.Any<GrainId>()).Returns(_ =>
        {
            dispatchedAfterMark = markSaved;
            return Task.FromResult(Result<StartJobStepError>.Success());
        });

        var firstAttempt = _job.Resume();
        (await Task.WhenAny(writingMark.Task, firstAttempt)).ShouldEqual(writingMark.Task);
        await _step.DidNotReceive().Start(Arg.Any<GrainId>());
        var overlappingResume = _job.ResumeForTesting();
        var overlappingResumeWaited = !overlappingResume.IsCompleted;
        var failure = new InvalidOperationException("state write failed");
        write.SetException(failure);
        (await firstAttempt).IsSuccess.ShouldBeFalse();
        overlappingResumeWaited.ShouldBeTrue();
        (await Catch.Exception(() => overlappingResume)).ShouldEqual(failure);
        _heldStorage.State.ReplayTargetCleared.ShouldBeFalse();

        onWrite = () =>
        {
            markSaved |= _heldStorage.State.ReplayTargetCleared;
            return Task.CompletedTask;
        };
        var retry = await _job.Resume();

        retry.IsSuccess.ShouldBeTrue();
        await _replayServiceClient.Received(2).BeginReplayFor(ReplayDetails);
        await _replayServiceClient.DidNotReceive().ResumeReplayFor(Arg.Any<ObserverDetails>());
        await _step.Received(1).Start(Arg.Any<GrainId>());
        dispatchedAfterMark.ShouldBeTrue();
    }
}
