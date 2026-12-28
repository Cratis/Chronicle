// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.for_ProjectionPipeline;

public class when_handling_throws_after_an_earlier_write_failed : given.a_pipeline_whose_write_conflicts
{
    readonly FailedPartition _earlier = new("source", 8UL);
    SinkEvent _event;
    Exception _error;

    protected override bool SupportsFencedGlobalWrites => false;

    protected override bool IsEventSourceKeyed => false;

    protected override bool UsesBulkWindow => true;

    void Establish()
    {
        _event = Substitute.For<SinkEvent>(new Key("source", ArrayIndexers.NoIndexers), (EventSequenceNumber)9UL);
        _event.End().Returns(_earlier);
        _sink.BeginEvent("test-projection", "source", 9UL, sharesDocuments: true).Returns(ValueTask.FromResult<SinkEvent?>(_event));
    }

    async Task Because()
    {
        var delivery = SomeEvent();
        _error = await Catch.Exception(() => _pipeline.Handle(delivery with { Context = delivery.Context with { SequenceNumber = 9UL } }));
    }

    [Fact] void should_carry_the_earlier_failure_in_the_exception() =>
        ((ProjectionHandlingException)_error).FailedPartitions.ShouldContainOnly(_earlier);
    [Fact] void should_end_the_delivery_event_once() => _event.Received(1).End();
    [Fact] void should_release_the_delivery_event_even_when_the_step_throws() => _event.Received(1).Dispose();
}
