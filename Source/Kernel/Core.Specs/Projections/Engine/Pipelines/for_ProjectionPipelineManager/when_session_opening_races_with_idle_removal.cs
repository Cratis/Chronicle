// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_session_opening_races_with_idle_removal : given.a_silo_sweeping_idle_pipelines
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_the_session_owner_reachable_until_its_blocked_end_completes(bool removeFirst)
    {
        await StartSweeping();
        var owner = await _manager.GetFor(_store, _namespace, _projection);
        var bindingSinkRequested = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var bindSink = new TaskCompletionSource<ISink>(TaskCreationOptions.RunContinuationsAsynchronously);
        var atBegin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishBegin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var atEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var replacementSink = Substitute.For<ISink>();
        var window = new BulkWindowId(Guid.NewGuid());
        FailedPartition[] ended = [new("source", 42UL)];

        _namespaceStorage.Sinks.GetFor(_readModel).Returns(_ =>
        {
            bindingSinkRequested.SetResult();
            return bindSink.Task;
        });
        _liveSink.BeginBulk().Returns(_ =>
        {
            atBegin.SetResult();
            return finishBegin.Task;
        });
        _liveSink.FlushBulk(Arg.Any<ProjectionId>()).Returns(new BulkFlushResult(window, []));
        _liveSink.EndBulk(Arg.Any<ProjectionId>(), Arg.Any<CancellationToken>()).Returns(async _ =>
        {
            atEnd.SetResult();
            await finishEnd.Task.WaitAsync(_deadline, TimeProvider.System);
            return ended.AsEnumerable();
        });

        Task<IProjectionPipeline>? rebuilding = null;
        if (removeFirst)
        {
            (await AdvancePastIdleTimeout()).ShouldEqual(0);
            rebuilding = _manager.GetFor(_store, _namespace, _projection);
            await bindingSinkRequested.Task.WaitAsync(_deadline, TimeProvider.System);
        }

        IProjectionPipeline? replacement = null;
        var opening = owner.BeginBulk();
        try
        {
            await atBegin.Task.WaitAsync(_deadline, TimeProvider.System);
            (await AdvancePastIdleTimeout()).ShouldEqual(1);
            FindBinding().ShouldEqual(owner);
            if (rebuilding is not null)
            {
                bindSink.TrySetResult(replacementSink);
                replacement = await rebuilding.WaitAsync(_deadline, TimeProvider.System);
                replacement.ShouldNotEqual(owner);
                FindBinding().ShouldEqual(owner);
            }
        }
        finally
        {
            bindSink.TrySetResult(replacementSink);
            finishBegin.TrySetResult();
            await opening.WaitAsync(_deadline, TimeProvider.System);
        }

        (await _catchup.FlushFor(_observer)).WindowId.ShouldEqual(window);
        var ending = _catchup.EndBulkFor(_observer, CancellationToken.None);
        try
        {
            await atEnd.Task.WaitAsync(_deadline, TimeProvider.System);
            if (replacement is null)
            {
                (await AdvancePastIdleTimeout()).ShouldEqual(0);
            }
            else
            {
                for (var elapsed = TimeSpan.Zero; elapsed <= ProjectionPipelineManager.IdleTimeout; elapsed += ProjectionPipelineManager.SweepInterval)
                {
                    await replacement.PreparePage([]);
                    (await Tick()).ShouldEqual(1);
                }
            }

            ending.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            finishEnd.TrySetResult();
        }

        (await ending.WaitAsync(_deadline, TimeProvider.System)).Single().ShouldEqual(ended[0]);
        FindBinding().ShouldEqual(replacement);
        await replacementSink.DidNotReceive().EndBulk(Arg.Any<CancellationToken>());
    }
}
