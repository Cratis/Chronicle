// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Graphs;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_delivery_outlasts_the_idle_timeout : given.a_silo_sweeping_idle_pipelines
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_complete_delivery_and_commit_its_write_after_the_binding_is_swept(bool graph)
    {
        await StartSweeping();
        var atWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var allowWrite = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        ExpandoObject? savedDocument = null;
        GraphChangeset? savedGraph = null;

        async Task<IEnumerable<FailedPartition>> Write(Action save)
        {
            atWrite.SetResult();
            await allowWrite.Task.WaitAsync(_deadline, TimeProvider.System);
            save();
            return [];
        }

        var graphSink = Substitute.For<IGraphSink>();
        _namespaceStorage.Sinks.GetGraphFor(_readModel).Returns(graphSink);
        graphSink.ApplyGraphChanges(Arg.Any<GraphChangeset>(), 42UL)
            .Returns(call => Write(() => savedGraph = call.Arg<GraphChangeset>()));
        _liveSink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), 42UL, Arg.Any<SinkWriteMode>())
            .Returns(async call => SinkWriteResult.Applied(await Write(() => savedDocument = call.Arg<IChangeset<AppendedEvent, ExpandoObject>>().CurrentState)));

        var pipeline = await _manager.GetFor(_store, _namespace, graph ? _graphProjection : _projection);
        FindBinding().ShouldEqual(pipeline);
        var delivery = pipeline.Handle(Incoming(_first, "Ada", 42UL));
        try
        {
            await atWrite.Task.WaitAsync(_deadline, TimeProvider.System);
            await AdvancePastIdleTimeout();
            FindBinding().ShouldBeNull();
            delivery.IsCompleted.ShouldBeFalse();
        }
        finally
        {
            allowWrite.TrySetResult();
            await delivery.WaitAsync(_deadline, TimeProvider.System);
        }

        if (graph)
        {
            ((UpsertNode)savedGraph!.Operations.Single()).Properties["id"].ShouldEqual("source");
        }
        else
        {
            ((IDictionary<string, object?>)savedDocument!)["oldName"].ShouldEqual("Ada");
        }
    }
}
