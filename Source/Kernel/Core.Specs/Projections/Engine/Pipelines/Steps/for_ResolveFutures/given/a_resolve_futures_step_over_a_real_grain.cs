// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.given;

public class a_resolve_futures_step_over_a_real_grain : a_resolve_futures_step
{
    protected FuturesTelemetry _telemetry;
    protected ProjectionFutures _grain;
    protected int _grainCalls;
    protected Func<int, Task>? _beforeGrainCall;
    protected IProjection _child;
    protected Action<ProjectionEventContext>? _onChildNext;

    async Task Establish()
    {
        _telemetry = new();
        (_grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key);
        _projectionFutures.GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>()).Returns(async call =>
        {
            if (_beforeGrainCall is not null) await _beforeGrainCall(_grainCalls + 1);
            _grainCalls++;
            return await _grain.GetFuturesWithReferencesIfChanged(call.Arg<ProjectionFuturesStamp?>());
        });
        _projectionFutures.ResolveFuture(Arg.Any<ProjectionFutureId>()).Returns(call => _grain.ResolveFuture(call.Arg<ProjectionFutureId>()));
        _tracker.HasPending = true;

        _child = Substitute.For<IProjection>().ReleasingEventsAsStored().ResolvingChildKeysFrom("id");
        _child.Parent.Returns(_projection);
        _child.Path.Returns(new ProjectionPath("children"));
        _child.ChildrenPropertyPath.Returns(new PropertyPath("children"));
        _child.OnNext(Arg.Do<ProjectionEventContext>(context => _onChildNext?.Invoke(context)));
        _projection.ChildProjections.Returns([_child]);

        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        _context = _context with
        {
            Key = new Key("parent-key", ArrayIndexers.NoIndexers),
            Changeset = new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), _event, state)
        };
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink, _telemetry.Metrics, FuturesTelemetry.Key);
    }

    void Destroy() => _telemetry.Dispose();

    protected IEnumerable<double> EntriesReturned => [.. _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesEntriesReturned).Select(reading => reading.Value)];

    protected int ListReads => _telemetry.Readings(WellKnownMetricNames.ProjectionFuturesListReads).Length;

    protected ProjectionFuture FutureAt(EventSequenceNumber sequenceNumber) => new(
        ProjectionFutureId.New(),
        _projection.Identifier,
        _event with { Context = _event.Context with { SequenceNumber = sequenceNumber } },
        PropertyPath.Root,
        new PropertyPath("children"),
        new PropertyPath("id"),
        new PropertyPath("id"),
        new Key("parent-key", ArrayIndexers.NoIndexers),
        DateTimeOffset.UtcNow)
    { EventSequenceId = EventSequenceId.Log };

    protected void ResolveWithoutChanges() => _onChildNext = _ => { };

    protected void ResolveWithAChild()
    {
        var children = 0;
        _onChildNext = context =>
            context.Changeset.AddChild<ExpandoObject>(new PropertyPath("children"), new PropertyPath("id"), $"child-{++children}", [], context.Key.ArrayIndexers);
    }
}
