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

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers.when_falling_back_to_the_sink_for_a_child_of_the_root.given;

public class a_child_of_the_root_without_parent_history : Specification
{
    protected const string RootKey = "root-key-123";
    protected const string ParentKey = "parent-key-456";
    protected const string ChildKey = "child-key-789";
    protected const string ChildEventSourceId = "child-stream-1";
    protected static readonly Key ExpectedKey = new(RootKey, new ArrayIndexers([new ArrayIndexer("hubs", "hubId", ChildKey)]));
    static readonly EventType _parentEventType = new("5f4f4368-6989-4d9d-a84e-7393e0b41cfd", 1);
    static readonly EventType _childEventType = new("02405794-91e7-4e4f-8ad1-f043070ca297", 1);
    static readonly PropertyPath _fallbackPath = "hubs.id";

    readonly KeyResolvers _keyResolvers = new(NullLogger<KeyResolvers>.Instance);
    readonly PreviewSink _preview = new("id");
    readonly IEventSequenceStorage _storage = Substitute.For<IEventSequenceStorage>();
    readonly ISink _sink = Substitute.For<ISink>();
    IProjection _childProjection;

    protected int ScopedFallbackCalls => CountFallbackCalls(nameof(ISink.TryFindRootKeyByChildValueInRoot));

    protected int UnscopedFallbackCalls => CountFallbackCalls(nameof(ISink.TryFindRootKeyByChildValue));

    void Establish()
    {
        var parent = Substitute.For<IProjection>();
        parent.EventTypes.Returns([_parentEventType]);
        parent.OwnEventTypes.Returns([_parentEventType]);
        parent.IdentifiedByProperty.Returns((PropertyPath)"id");
        parent.Path.Returns((ProjectionPath)"configurations");
        parent.ChildrenPropertyPath.Returns(PropertyPath.NotSet);
        parent.HasParent.Returns(false);
        parent.Parent.Returns((IProjection?)null);

        _childProjection = Substitute.For<IProjection>();
        _childProjection.HasParent.Returns(true);
        _childProjection.Parent.Returns(parent);
        _childProjection.ChildrenPropertyPath.Returns((PropertyPath)"hubs");
        _childProjection.IdentifiedByProperty.Returns((PropertyPath)"hubId");
        _childProjection.Path.Returns((ProjectionPath)"configurations -> hubs");

        _storage.WithParentHistory(ParentKey);
        _sink.TryFindRootKeyByChildValue(Arg.Any<PropertyPath>(), Arg.Any<object>()).ReturnsForAnyArgs(call =>
            _preview.TryFindRootKeyByChildValue(call.ArgAt<PropertyPath>(0), call.ArgAt<object>(1)));
        _sink.TryFindRootKeyByChildValueInRoot(Arg.Any<PropertyPath>(), Arg.Any<object>(), Arg.Any<Key>()).ReturnsForAnyArgs(call =>
            _preview.TryFindRootKeyByChildValueInRoot(call.ArgAt<PropertyPath>(0), call.ArgAt<object>(1), call.ArgAt<Key>(2)));
    }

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
            new(
                _childEventType,
                EventSourceType.Default,
                eventSourceId,
                EventStreamType.All,
                EventStreamId.Default,
                1,
                DateTimeOffset.UtcNow,
                "123b8935-a1a4-410d-aace-e340d48f0aa0",
                "41f18595-4748-4b01-88f7-4c0d0907aa90",
                CorrelationId.New(),
                [],
                Identity.System,
                [],
                EventHash.NotSet),
            new { parentId = ParentKey, childId = ChildKey }.AsExpandoObject());

        return _keyResolvers.FromParentHierarchy(
            _childProjection,
            _keyResolvers.FromEventValueProvider(EventValueProviders.EventContent("childId")),
            _keyResolvers.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
            "hubId")(_storage, _sink, @event);
    }

    int CountFallbackCalls(string method) => _sink.ReceivedCalls().Count(call =>
        call.GetMethodInfo().Name == method && call.GetArguments() is [PropertyPath path, string value, ..] &&
        path == _fallbackPath && value == ParentKey);
}
