// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Projections.Engine.for_KeyResolvers;

public class when_the_child_event_is_also_a_parent_event_without_a_key : Specification
{
    static readonly EventType _eventType = new("ParentAndChild", EventTypeGeneration.First);

    KeyResolvers _keyResolvers;
    IProjection _child;
    IEventSequenceStorage _storage;
    AppendedEvent _event;
    KeyResolverResult _result;

    void Establish()
    {
        _keyResolvers = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        var root = Substitute.For<IProjection>().ReleasingEventsAsStored();
        root.Path.Returns(new ProjectionPath("Root"));
        root.EventTypes.Returns([_eventType]);
        root.OwnEventTypes.Returns([_eventType]);
        root.IdentifiedByProperty.Returns(PropertyPath.NotSet);
        root.GetKeyResolverFor(_eventType).Returns(_ => (_, _, _) => Task.FromResult(KeyResolverResult.Unresolvable()));

        _child = Substitute.For<IProjection>().ReleasingEventsAsStored();
        _child.Path.Returns(new ProjectionPath("Root.Children"));
        _child.OwnEventTypes.Returns([_eventType]);
        _child.HasParent.Returns(true);
        _child.Parent.Returns(root);
        _child.ChildrenPropertyPath.Returns((PropertyPath)"children");
        _child.IdentifiedByProperty.Returns((PropertyPath)"childId");

        _storage = Substitute.For<IEventSequenceStorage>();
        _event = new(EventContext.EmptyWithEventSourceId("child") with { EventType = _eventType, SequenceNumber = 2 }, new { parentId = "parent" }.AsExpandoObject());
    }

    async Task Because() => _result = await _keyResolvers.FromParentHierarchy(
        _child,
        _keyResolvers.FromEventSourceId,
        _keyResolvers.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
        "childId")(_storage, Substitute.For<ISink>(), _event);

    [Fact] void should_leave_the_child_unresolvable() => _result.ShouldBeOfExactType<UnresolvableKey>();
}
