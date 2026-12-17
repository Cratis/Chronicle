// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.given;

public class a_direct_child : Specification
{
    protected const string ParentKey = "parent-key-456";
    protected const string ChildKey = "child-key-789";
    protected const string ChildEventSourceId = "child-stream-1";
    static readonly EventType _parentEventType = new("5f4f4368-6989-4d9d-a84e-7393e0b41cfd", 1);
    static readonly EventType _childEventType = new("02405794-91e7-4e4f-8ad1-f043070ca297", 1);

    readonly KeyResolvers _keyResolvers = new(NullLogger<KeyResolvers>.Instance);
    readonly PreviewSink _preview = new("id");
    readonly ISink _sink = Substitute.For<ISink>();
    readonly List<SinkQuery> _sinkQueries = [];
    IProjection _parentProjection;
    IProjection _childProjection;

    protected IEventSequenceStorage Storage { get; } = Substitute.For<IEventSequenceStorage>();

    protected IEnumerable<SinkQuery> SinkQueries => _sinkQueries;

    void Establish()
    {
        _parentProjection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _parentProjection.EventTypes.Returns([_parentEventType]);
        _parentProjection.OwnEventTypes.Returns([_parentEventType]);
        _parentProjection.IdentifiedByProperty.Returns((PropertyPath)"id");
        _parentProjection.Path.Returns((ProjectionPath)"configurations");
        _parentProjection.ChildrenPropertyPath.Returns(PropertyPath.NotSet);
        _parentProjection.HasParent.Returns(false);
        _parentProjection.Parent.Returns((IProjection?)null);

        _childProjection = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _childProjection.HasParent.Returns(true);
        _childProjection.Parent.Returns(_parentProjection);
        _childProjection.ChildrenPropertyPath.Returns((PropertyPath)"hubs");
        _childProjection.IdentifiedByProperty.Returns((PropertyPath)"hubId");
        _childProjection.Path.Returns((ProjectionPath)"configurations -> hubs");

        Storage.WithParentHistory(ParentKey);
        _sink.FindOrDefault(Arg.Any<Key>()).Returns(call => _preview.FindOrDefault(call.Arg<Key>()));
        _sink.TryFindRootKeyByChildValue(Arg.Any<PropertyPath>(), Arg.Any<object>()).ReturnsForAnyArgs(call =>
        {
            var path = call.ArgAt<PropertyPath>(0);
            var value = call.ArgAt<object>(1);
            _sinkQueries.Add(new(path, value));
            return _preview.TryFindRootKeyByChildValue(path, value);
        });
        _sink.TryFindRootKeyByChildValueInRoot(Arg.Any<PropertyPath>(), Arg.Any<object>(), Arg.Any<Key>()).ReturnsForAnyArgs(call =>
        {
            var path = call.ArgAt<PropertyPath>(0);
            var value = call.ArgAt<object>(1);
            var root = call.ArgAt<Key>(2);
            _sinkQueries.Add(new(path, value, root.Value));
            return _preview.TryFindRootKeyByChildValueInRoot(path, value, root);
        });
    }

    protected void AddParentHistory()
    {
        var parentEvent = new AppendedEvent(CreateContext(_parentEventType, ParentKey, EventSequenceNumber.First), new { id = ParentKey }.AsExpandoObject());
        _parentProjection.GetKeyResolverFor(_parentEventType).Returns(_keyResolvers.FromEventSourceId);
        Storage.WithParentHistory(ParentKey, parentEvent);
    }

    protected static Key ChildPlacement(string root) => new(root, new ArrayIndexers([new ArrayIndexer("hubs", "hubId", ChildKey)]));

    protected void AddRoot(string root, params string[] hubIds)
    {
        var document = new
        {
            id = root,
            hubs = hubIds.Select(id => new { id }).ToArray()
        }.AsExpandoObject();
        _preview.Set(root, document, 1);
    }

    protected Task<KeyResolverResult> Resolve(string eventSourceId)
    {
        var @event = new AppendedEvent(
            CreateContext(_childEventType, eventSourceId, 1),
            new { parentId = ParentKey, childId = ChildKey }.AsExpandoObject());

        return _keyResolvers.FromParentHierarchy(
            _childProjection,
            _keyResolvers.FromEventValueProvider(EventValueProviders.EventContent("childId")),
            _keyResolvers.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
            "hubId")(Storage, _sink, @event);
    }

    static EventContext CreateContext(EventType eventType, string eventSourceId, EventSequenceNumber sequenceNumber) => new(
        eventType,
        EventSourceType.Default,
        eventSourceId,
        EventStreamType.All,
        EventStreamId.Default,
        sequenceNumber,
        DateTimeOffset.UtcNow,
        "123b8935-a1a4-410d-aace-e340d48f0aa0",
        "41f18595-4748-4b01-88f7-4c0d0907aa90",
        CorrelationId.New(),
        [],
        Identity.System,
        [],
        EventHash.NotSet);

    protected readonly record struct SinkQuery(PropertyPath Path, object Value, object? Root = null);
}
