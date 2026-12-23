// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.given;

public class a_reference_waiting_for_its_parent : a_resolve_futures_step_over_a_real_grain
{
    protected static readonly EventType _parentEventType = new("ParentEvent", EventTypeGeneration.First);
    protected IClusterReleases _releases;
    protected ProjectionFuture _original;
    protected string _storedParentId = "parent-key";
    protected string[] _erasedProperties = [];
    protected for_ProjectionPipelineManager.given.ManualTimeProvider _time;
    protected bool _readFails;
    protected int _eventReads;
    protected int _applied;

    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        (_grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: _releases);
        _original = FutureAt(8);
        await _grain.AddFutureReference(ProjectionFutureReference.From(_original, EventSequenceId.Log), pinned: true);

        _projection.GenerationDelivery.Returns(EventGenerationDelivery.Pinned);
        _projection.OwnEventTypes.Returns([_parentEventType]);
        _projection.ReleaseEvent(Arg.Any<EventType>(), Arg.Any<AppendedEvent>()).Returns(call => call.Arg<AppendedEvent>());
        _child.HasParent.Returns(true);
        _child.ChildProjections.Returns([]);
        _child.EventTypes.Returns([_event.Context.EventType]);
        var resolver = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        _child.GetKeyResolverFor(_event.Context.EventType).Returns(resolver.FromParentHierarchy(
            _child,
            resolver.FromEventValueProvider(EventValueProviders.EventContent("childId")),
            resolver.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
            "id"));
        _onChildNext = _ => _applied++;
        _eventSequenceStorage.GetRange(Arg.Any<EventSequenceNumber>(), Arg.Any<EventSequenceNumber>()).Returns(_ =>
        {
            _eventReads++;
            if (_readFails) throw new InvalidOperationException("The event cannot be read.");
            var cursor = Substitute.For<IEventCursor>();
            cursor.Current.Returns([StoredEvent()]);
            cursor.MoveNext().Returns(true, false);
            return cursor;
        });
        _time = new();
        _tracker = new ProjectionFuturesTracker(_time);
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink, _telemetry.Metrics, FuturesTelemetry.Key);
    }

    protected async Task HandleEventFor(string documentKey, EventType? eventType = null) =>
        await _step.Perform(_projection, ContextFor(documentKey, eventType));

    protected ProjectionEventContext ContextFor(string documentKey, EventType? eventType = null)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)[WellKnownProperties.ReadModelInstanceInitialized] = true;
        var @event = eventType is null ? _event : _event with { Context = _event.Context with { EventType = eventType } };
        return new(
            new Key(documentKey, ArrayIndexers.NoIndexers),
            @event,
            new Changeset<AppendedEvent, ExpandoObject>(new ObjectComparer(), @event, state),
            ProjectionOperationType.None,
            NeedsInitialState: false);
    }

    AppendedEvent StoredEvent() => _original.Event with
    {
        Content = new { parentId = _storedParentId, childId = "child-key" }.AsExpandoObject(),
        ErasedProperties = _erasedProperties
    };
}
