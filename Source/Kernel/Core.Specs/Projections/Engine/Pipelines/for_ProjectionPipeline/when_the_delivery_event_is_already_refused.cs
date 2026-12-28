// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline;

public class when_the_delivery_event_is_already_refused : given.a_pipeline_whose_write_conflicts
{
    readonly FailedPartition _refusal = new FailedPartition("source", 9UL) { IsRefusalOnly = true };
    SinkEvent _event;
    ProjectionEventContext _result;

    protected override bool UsesBulkWindow => true;

    void Establish()
    {
        _event = Substitute.For<SinkEvent>(new Key("source", ArrayIndexers.NoIndexers), (EventSequenceNumber)9UL);
        _event.IsRefused.Returns(true);
        _event.End().Returns(_refusal);
        _sink.BeginEvent("test-projection", "source", 9UL, sharesDocuments: false).Returns(ValueTask.FromResult<SinkEvent?>(_event));
    }

    async Task Because()
    {
        var delivery = SomeEvent();
        _result = await _pipeline.Handle(delivery with { Context = delivery.Context with { SequenceNumber = 9UL } });
    }

    [Fact] void should_stop_before_doing_any_work() => _step.Changesets.ShouldBeEmpty();
    [Fact] void should_return_one_failure_for_the_delivery() => _result.FailedPartitions.ShouldContainOnly(_refusal);
    [Fact] void should_end_the_delivery_once() => _event.Received(1).End();
}
