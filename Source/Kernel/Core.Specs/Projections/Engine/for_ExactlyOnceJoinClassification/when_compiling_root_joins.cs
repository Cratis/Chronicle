// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.for_ExactlyOnceJoinClassification;

public class when_compiling_root_joins : for_ProjectionDefinitionInitialization.given.a_definition_with_children
{
    static readonly EventType _joinEvent = new("Joined", 1);

    [Theory]
    [InlineData("root join", true)]
    [InlineData("global", false)]
    [InlineData("from every", false)]
    [InlineData("children", false)]
    [InlineData("nested", false)]
    [InlineData("no join", false)]
    [InlineData("join keyed by a property", false)]
    [InlineData("own event keyed by a property", false)]
    public async Task should_allow_only_root_joins_keyed_by_event_source(string shape, bool eligible)
    {
        var definition = _definition with
        {
            From = new Dictionary<EventType, FromDefinition> { [Event] = From },
            Join = new Dictionary<EventType, JoinDefinition> { [_joinEvent] = Join },
            Children = new Dictionary<PropertyPath, ChildrenDefinition>()
        };
        definition = shape switch
        {
            "global" => definition with { Scope = ProjectionScope.Global },
            "from every" => definition with { SubscribesToAllEvents = true },
            "children" => definition with { Children = _definition.Children },
            "nested" => definition with { Nested = new Dictionary<PropertyPath, ChildrenDefinition> { ["details"] = Child() } },
            "no join" => definition with { Join = new Dictionary<EventType, JoinDefinition>() },
            "join keyed by a property" => definition with { Join = new Dictionary<EventType, JoinDefinition> { [_joinEvent] = Join with { Key = "id" } } },
            "own event keyed by a property" => definition with { From = new Dictionary<EventType, FromDefinition> { [Event] = From with { Key = "id" } } },
            _ => definition
        };
        var schema = await JsonSchema.FromJsonAsync("""{"type":"object","properties":{"id":{"type":"string"}}}""");
        var projection = await _factory.Create(
            _eventStore,
            _namespace,
            definition,
            _readModel,
            [new EventTypeSchema(Event, EventTypeOwner.Client, EventTypeSource.Code, schema), new EventTypeSchema(_joinEvent, EventTypeOwner.Client, EventTypeSource.Code, schema)]);

        projection.SupportsExactlyOnceJoinWrites.ShouldEqual(eligible);
    }
}
