// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.Engine;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Changes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

using EngineProjection = Cratis.Chronicle.Projections.Engine.IProjection;
using SinkFailedPartition = Cratis.Chronicle.Storage.Sinks.FailedPartition;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_receiving_live_events.given;

public class a_subscriber_with_an_open_bulk_window : a_subscriber_receiving_bulk_results
{
    protected readonly List<(Key Partition, EventSequenceNumber SequenceNumber)> _queued = [];
    protected readonly List<(Key Partition, EventSequenceNumber SequenceNumber)> _stored = [];
    protected readonly List<SinkFailedPartition> _failuresWhenDrained = [];
    protected ISink _sink;

    async Task Establish()
    {
        _event = _event with { Context = _event.Context with { EventSourceId = _partition.Value.ToString()! } };

        _sink = Substitute.For<ISink>();
        _sink.ApplyChangesWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call =>
            {
                _queued.Add((call.Arg<Key>(), call.Arg<EventSequenceNumber>()));
                return SinkWriteResult.Applied([]);
            });
        _sink.ApplyChangesImmediatelyWithResult(Arg.Any<Key>(), Arg.Any<IChangeset<AppendedEvent, ExpandoObject>>(), Arg.Any<EventSequenceNumber>(), Arg.Any<SinkWriteMode>())
            .Returns(call =>
            {
                var key = call.Arg<Key>();
                var sequenceNumber = call.Arg<EventSequenceNumber>();
                var failures = Drain();

                // Like the sink, do not write past an earlier event of the same partition that has just failed.
                if (!Array.Exists(failures, failure => failure.EventSourceId == key && failure.EventSequenceNumber < sequenceNumber))
                {
                    _stored.Add((key, sequenceNumber));
                }
                return SinkWriteResult.Applied(failures);
            });
        _sink.FlushBulk().Returns(_ => new BulkFlushResult(null, Drain()));

        _projection.IsEventSourceKeyed.Returns(true);
        _projection.GetOperationTypeFor(Arg.Any<EventType>()).Returns(ProjectionOperationType.From);

        var pipeline = new ProjectionPipeline(
            _projection,
            _sink,
            Substitute.For<IChangesetStorage>(),
            Substitute.For<IObjectComparer>(),
            [new ChangingStep(), new SaveChanges(_sink, Substitute.For<IChangesetStorage>(), false, Substitute.For<ILogger<SaveChanges>>())],
            new ProjectionHandleLock(),
            Substitute.For<IReplayScopedCache>(),
            NullLogger<ProjectionPipeline>.Instance,
            () => Task.CompletedTask);
        await pipeline.BeginBulk();

        // The subscriber gets the real pipeline itself, so whichever way it asks the pipeline to handle an event is exercised.
        _pipelines.GetFor(_key.EventStore, _key.Namespace, _projection).Returns(pipeline);
        await _subscriber.OnProjectionDefinitionsChanged(_definition);
    }

    protected Task<ObserverSubscriberResult> Deliver(ObservationOrigin origin, EventSequenceNumber sequenceNumber) =>
        _subscriber.OnNext(
            _partition,
            [_event with { Context = _event.Context with { SequenceNumber = sequenceNumber } }],
            new ObserverSubscriberContext(null) { Origin = origin });

    SinkFailedPartition[] Drain()
    {
        _stored.AddRange(_queued.Where(write => !_failuresWhenDrained.Exists(failure => failure.EventSourceId == write.Partition && failure.EventSequenceNumber == write.SequenceNumber)));
        _queued.Clear();
        var failures = _failuresWhenDrained.ToArray();
        _failuresWhenDrained.Clear();
        return failures;
    }

    sealed class ChangingStep : ICanPerformProjectionPipelineStep
    {
        public ValueTask<ProjectionEventContext> Perform(EngineProjection projection, ProjectionEventContext context)
        {
            var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
            changeset.HasChanges.Returns(true);
            changeset.Changes.Returns([]);
            changeset.CurrentState.Returns(new ExpandoObject());
            return ValueTask.FromResult(context with { Key = new Key(context.Event.Context.EventSourceId.Value, ArrayIndexers.NoIndexers), Changeset = changeset });
        }
    }
}
