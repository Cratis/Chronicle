// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_a_child_from_is_update_only : given.a_projection_factory_for_definitions
{
    [Theory]
    [InlineData("child")]
    [InlineData("join")]
    [InlineData("parent key")]
    async Task should_reject_the_definition(string placement)
    {
        var handler = new FromDefinition(new Dictionary<PropertyPath, string>(), PropertyExpression.NotSet, null) { UpdateOnly = true };
        var root = new Dictionary<EventType, FromDefinition>();
        var children = new Dictionary<PropertyPath, ChildrenDefinition>();
        var joins = new Dictionary<EventType, JoinDefinition>();
        switch (placement)
        {
            case "child":
                children["entries"] = new(
                    "entryId",
                    new Dictionary<EventType, FromDefinition> { [_slotAssigned] = handler },
                    joins,
                    new Dictionary<PropertyPath, ChildrenDefinition>(),
                    new(new Dictionary<PropertyPath, string>(), false),
                    new Dictionary<EventType, RemovedWithDefinition>(),
                    new Dictionary<EventType, RemovedWithJoinDefinition>());
                break;
            case "join":
                joins[_slotAssigned] = new("id", new Dictionary<PropertyPath, string>(), PropertyExpression.NotSet);
                root[_slotAssigned] = handler;
                break;
            case "parent key":
                root[_slotAssigned] = handler with { ParentKey = "parentId" };
                break;
        }
        var definition = CreateProjectionDefinition(root, children) with { Join = joins };

        await Assert.ThrowsAsync<UpdateOnlyIsOnlySupportedForRootFrom>(() =>
            _factory.Create(_eventStore, _namespace, definition, CreateReadModelDefinition(), []));
    }
}
