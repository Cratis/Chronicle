// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

[PerFactSpecificationLifecycle]
public class when_a_replay_page_is_held_during_delivery : given.a_silo_sweeping_idle_pipelines
{
    [Fact]
    public async Task should_retain_the_prepared_page_and_let_the_owning_pipeline_finish_its_replay()
    {
        await StartSweeping();
        var sink = Substitute.For<ISink, ISinkPagePrefetch>();
        _namespaceStorage.Sinks.GetFor(_readModel).Returns(sink);
        var pageCache = (ISinkPagePrefetch)sink;
        var prepared = false;
        pageCache.When(cache => cache.PrefetchPage(Arg.Any<IEnumerable<Key>>())).Do(_ => prepared = true);
        pageCache.When(cache => cache.ClearPrefetchPage()).Do(_ => prepared = false);
        var atWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var atEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var finishEnd = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        FailedPartition[] endResult = [new("source", 42UL)];

        sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), 42UL, Arg.Any<SinkWriteMode>()).Returns(async _ =>
        {
            atWrite.SetResult();
            await finishWrite.Task.WaitAsync(_deadline, TimeProvider.System);
            return SinkWriteResult.Applied([]);
        });
        sink.EndReplay(_replay, Arg.Any<ProjectionId>()).Returns(async _ =>
        {
            atEnd.SetResult();
            await finishEnd.Task.WaitAsync(_deadline, TimeProvider.System);
            return endResult.AsEnumerable();
        });

        var pipeline = await _manager.GetFor(_store, _namespace, _projection);
        await pipeline.BeginReplay(_replay);
        var @event = Incoming(_first, "Ada", 42UL);
        await pipeline.PreparePage([@event]);
        var delivery = pipeline.Handle(@event);
        try
        {
            await atWrite.Task.WaitAsync(_deadline, TimeProvider.System);
            (await AdvancePastIdleTimeout()).ShouldEqual(1);
            FindBinding().ShouldEqual(pipeline);
            prepared.ShouldBeTrue();
        }
        finally
        {
            finishWrite.TrySetResult();
            await delivery.WaitAsync(_deadline, TimeProvider.System);
            pipeline.ClearPreparedPage();
        }

        var end = FindBinding()!.EndReplay(_replay);
        try
        {
            await atEnd.Task.WaitAsync(_deadline, TimeProvider.System);
            (await AdvancePastIdleTimeout()).ShouldEqual(0);
            end.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            finishEnd.TrySetResult();
        }

        (await end.WaitAsync(_deadline, TimeProvider.System)).Single().ShouldEqual(endResult[0]);
        prepared.ShouldBeFalse();
    }
}
