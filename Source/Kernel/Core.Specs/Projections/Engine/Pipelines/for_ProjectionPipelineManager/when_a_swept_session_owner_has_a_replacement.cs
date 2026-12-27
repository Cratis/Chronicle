// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Graphs;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipelineManager;

public class when_a_swept_session_owner_has_a_replacement : given.a_silo_sweeping_idle_pipelines
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_flush_and_end_the_old_session_without_replacing_the_new_binding(bool graph)
    {
        await StartSweeping();
        var originalGraphSink = Substitute.For<IGraphSink>();
        var replacementGraphSink = Substitute.For<IGraphSink>();
        _namespaceStorage.Sinks.GetGraphFor(_readModel).Returns(originalGraphSink, replacementGraphSink);
        var replacementSink = Substitute.For<ISink>();
        _namespaceStorage.Sinks.GetFor(_readModel).Returns(_liveSink, replacementSink);
        var projection = graph ? _graphProjection : _projection;
        var original = await _manager.GetFor(_store, _namespace, projection);
        await AdvancePastIdleTimeout();
        FindBinding().ShouldBeNull();
        var replacement = await _manager.GetFor(_store, _namespace, projection);
        replacement.ShouldNotEqual(original);

        var flushed = new BulkFlushResult(new BulkWindowId(Guid.NewGuid()), []);
        FailedPartition[] ended = [new("source", 42UL)];
        originalGraphSink.FlushBulk().Returns(flushed);
        originalGraphSink.EndBulk().Returns(ended);
        _liveSink.FlushBulk(Arg.Any<ProjectionId>()).Returns(flushed);
        _liveSink.EndBulk(Arg.Any<ProjectionId>(), Arg.Any<CancellationToken>()).Returns(ended);

        await original.BeginBulk();
        FindBinding().ShouldEqual(original);
        (await _manager.GetFor(_store, _namespace, projection)).ShouldEqual(replacement);
        (await _catchup.FlushFor(_observer)).WindowId.ShouldEqual(flushed.WindowId);
        (await _catchup.EndBulkFor(_observer, CancellationToken.None)).Single().ShouldEqual(ended[0]);
        FindBinding().ShouldEqual(replacement);
        await replacementGraphSink.DidNotReceive().EndBulk();
        await replacementSink.DidNotReceive().EndBulk(Arg.Any<CancellationToken>());
    }
}
