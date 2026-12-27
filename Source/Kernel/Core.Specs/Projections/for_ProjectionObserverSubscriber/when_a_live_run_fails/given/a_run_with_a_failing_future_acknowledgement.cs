// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_a_live_run_fails.given;

public class a_run_with_a_failing_future_acknowledgement : a_run_using_the_projection_pipeline
{
    protected static readonly Key _otherPartition = (Key)"another-partition";
    protected static readonly Key _previouslyReportedPartition = (Key)"previously-reported-partition";
    protected readonly InvalidOperationException _error = new("future acknowledgement failed");
    protected AppendedEvent _previousEvent;
    Key _futureKey;
    IChangeset<AppendedEvent, ExpandoObject> _futureChangeset;

    void Establish()
    {
        _previousEvent = _event with { Context = _event.Context with { SequenceNumber = 9UL } };
        _futureKey = (Key)"future-target";
        _futureChangeset = new Changeset<AppendedEvent, ExpandoObject>(
            new ObjectComparer(),
            _event with { Context = _event.Context with { EventSourceId = "future-source", SequenceNumber = 3UL } },
            new ExpandoObject());
        var futureId = ProjectionFutureId.New();
        var futures = Substitute.For<IProjectionFuturesStore>();
        futures.ResolveFuture(futureId).Returns(Task.FromException(_error));
        var prepare = Substitute.For<ICanPerformProjectionPipelineStep>();
#pragma warning disable CA2012 // Configuring the substitute; the ValueTask is the stubbed call, not an operation to await
        prepare.Perform(_projection, Arg.Any<ProjectionEventContext>()).Returns(call =>
        {
            var context = call.Arg<ProjectionEventContext>();
            if (context.EventSequenceNumber == _event.Context.SequenceNumber)
            {
                context.AddPendingFutureSave(_futureKey, _futureChangeset, futureId);
            }
            else
            {
                context.AddPendingFutureSave(_futureKey, _futureChangeset);
            }

            return ValueTask.FromResult(context with { Key = _partition });
        });
#pragma warning restore CA2012
        DrainFailures(_previousEvent.Context.SequenceNumber, new FailedPartition(_previouslyReportedPartition, 5UL));
        UsePipeline(prepare, new SaveChanges(futures, _sink, _changesets, false, NullLogger<SaveChanges>.Instance));
    }

    protected void DrainFailures(EventSequenceNumber sequenceNumber, params FailedPartition[] failures) =>
        _sink.ApplyChangesImmediately(_futureKey, _futureChangeset, sequenceNumber, SinkWriteMode.Always).Returns(Task.FromResult<IEnumerable<FailedPartition>>(failures));
}
