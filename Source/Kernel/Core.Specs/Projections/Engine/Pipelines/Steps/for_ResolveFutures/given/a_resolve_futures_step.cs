// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Federation.given;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.given;

public class a_resolve_futures_step : Specification
{
    protected ResolveFutures _step;
    protected ICanProtectFutureChangesets _futureProtection = Substitute.For<ICanProtectFutureChangesets>();
    protected IProjectionFutures _projectionFutures;
    protected ProjectionFuturesTracker _tracker;
    protected ITypeFormats _typeFormats;
    protected IObjectComparer _objectComparer;
    protected CapturingLogger<ResolveFutures> _logger;
    protected IEventSequenceStorage _eventSequenceStorage;
    protected ISink _sink;
    protected IProjection _projection;
    protected ProjectionEventContext _context;
    protected AppendedEvent _event;

    void Establish()
    {
        _projectionFutures = Substitute.For<IProjectionFutures>();
        _projectionFutures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([]));
        _projectionFutures.ServeFuturesFromTheFullList();
        _tracker = new ProjectionFuturesTracker();
        _typeFormats = Substitute.For<ITypeFormats>();
        _objectComparer = Substitute.For<IObjectComparer>();
        _logger = new();
        _eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
        _sink = Substitute.For<ISink>();
        _step = new ResolveFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _typeFormats, _objectComparer, _futureProtection, _logger, _eventSequenceStorage, _sink);

        _projection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _projection.Identifier.Returns(new ProjectionId("test-projection"));
        _projection.EventSequenceId.Returns(EventSequenceId.Log);
        _projection.TargetReadModelSchema.Returns(new JsonSchema());
        _projection.ChildProjections.Returns([]);
        _projection.ChildrenPropertyPath.Returns(PropertyPath.Root);

        _event = AppendedEvent.EmptyWithEventType(new EventType("TestEvent", EventTypeGeneration.First));

        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.CurrentState.Returns(new ExpandoObject());

        _context = new ProjectionEventContext(
            new Key("test-key", ArrayIndexers.NoIndexers),
            _event,
            changeset,
            ProjectionOperationType.None,
            NeedsInitialState: false);
    }

    protected ProjectionFuture CreateFuture() => new(
        new ProjectionFutureId(Guid.NewGuid()),
        new ProjectionId("test-projection"),
        _event,
        PropertyPath.NotSet,
        new PropertyPath("NonMatchingChild"),
        PropertyPath.NotSet,
        PropertyPath.NotSet,
        new Key("parent-key", ArrayIndexers.NoIndexers),
        DateTimeOffset.UtcNow)
    { EventSequenceId = EventSequenceId.Log };
}
