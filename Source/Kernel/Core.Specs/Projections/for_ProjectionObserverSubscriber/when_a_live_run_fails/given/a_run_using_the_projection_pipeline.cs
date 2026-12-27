// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails.given;

public class a_run_using_the_projection_pipeline : for_ProjectionObserverSubscriber.given.a_subscriber_receiving_bulk_results
{
    protected ISink _sink;
    protected IChangesetStorage _changesets;

    void Establish()
    {
        _event = _event with { Context = _event.Context with { EventSourceId = "the-partition", SequenceNumber = 10UL } };
        _sink = Substitute.For<ISink>();
        _sink.FlushBulk(Arg.Any<ProjectionId>()).Returns(new BulkFlushResult(null, []));
        _changesets = Substitute.For<IChangesetStorage>();
    }

    protected void UsePipeline(params ICanPerformProjectionPipelineStep[] steps)
    {
        var pipeline = new ProjectionPipeline(
            _projection,
            _sink,
            _changesets,
            new ObjectComparer(),
            steps,
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            () => Task.CompletedTask);
        _cachedPipeline.Handle(Arg.Any<AppendedEvent>()).Returns(call => pipeline.Handle(call.Arg<AppendedEvent>()));
        _cachedPipeline.FlushBulk().Returns(_ => pipeline.FlushBulk());
        _cachedPipeline.When(writer => writer.ReturnFailures(Arg.Any<IEnumerable<Storage.Sinks.FailedPartition>>()))
            .Do(call => pipeline.ReturnFailures(call.Arg<IEnumerable<Storage.Sinks.FailedPartition>>()));
    }

    protected async Task Deliver(ObservationOrigin origin, params AppendedEvent[] events) =>
        _result = await _subscriber.OnNext(_partition, events, new(null) { Origin = origin });
}
