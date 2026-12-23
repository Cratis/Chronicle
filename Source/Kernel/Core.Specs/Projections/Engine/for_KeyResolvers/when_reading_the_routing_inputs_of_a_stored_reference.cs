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

public class when_reading_the_routing_inputs_of_a_stored_reference : Specification
{
    readonly IEventSequenceStorage _eventSequenceStorage = Substitute.For<IEventSequenceStorage>();
    readonly ISink _sink = Substitute.For<ISink>();
    readonly EventType _childEventType = new("child-added", 1);
    KeyResolver _resolver;

    void Establish()
    {
        var parent = Substitute.For<IProjection>();
        parent.OwnEventTypes.Returns([new EventType("parent-added", 1)]);
        var child = Substitute.For<IProjection>();
        child.HasParent.Returns(true);
        child.Parent.Returns(parent);
        child.Path.Returns(new ProjectionPath("children"));
        child.ChildProjections.Returns([]);
        child.ChildrenPropertyPath.Returns(new PropertyPath("children"));
        child.EventTypes.Returns([_childEventType]);

        var resolvers = new KeyResolvers(NullLogger<KeyResolvers>.Instance);
        _resolver = resolvers.FromParentHierarchy(
            child,
            resolvers.Composite(new Dictionary<PropertyPath, ValueProvider<AppendedEvent>>
            {
                ["region"] = EventValueProviders.EventContent("region"),
                ["number"] = EventValueProviders.EventContent("number")
            }),
            resolvers.FromEventValueProvider(EventValueProviders.EventContent("parentId")),
            new PropertyPath("id"));
    }

    [Fact]
    public async Task should_not_search_for_the_parent()
    {
        var @event = Event();
        using var scope = new StoredFutureKeyScope(@event);

        await _resolver(_eventSequenceStorage, _sink, @event);

        scope.Keys!.Value.Parent.Value.ShouldEqual("parent");
        ((IDictionary<string, object?>)scope.Keys!.Value.Child.Value)["number"].ShouldEqual("7");
        _eventSequenceStorage.ReceivedCalls().ShouldBeEmpty();
        _sink.ReceivedCalls().ShouldBeEmpty();
    }

    [Theory]
    [InlineData("parentId")]
    [InlineData("region")]
    [InlineData("number")]
    public async Task should_report_an_erased_part_of_a_key(string erased)
    {
        var @event = Event() with { ErasedProperties = [erased] };
        using var scope = new StoredFutureKeyScope(@event);

        await Assert.ThrowsAsync<InvalidOperationException>(() => _resolver(_eventSequenceStorage, _sink, @event));

        scope.ReadErasedKey.ShouldBeTrue();
        scope.Keys.ShouldBeNull();
    }

    AppendedEvent Event() => AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(_childEventType, 8) with
    {
        Content = new { parentId = "parent", region = "north", number = "7" }.AsExpandoObject()
    };
}
