// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.ReadModels.for_ReadModelInstanceVisibilities.when_getting_visibility;

public class and_the_root_has_only_children_with_a_nested_removal : given.a_visibility_resolver
{
    static readonly EventType _event = new("Removed", 1);

    void Establish()
    {
        var nested = new ChildrenDefinition(
            "id",
            new Dictionary<EventType, FromDefinition>(),
            new Dictionary<EventType, JoinDefinition>(),
            new Dictionary<PropertyPath, ChildrenDefinition>(),
            new(new Dictionary<PropertyPath, string>(), false),
            new Dictionary<EventType, RemovedWithDefinition> { [_event] = new(PropertyExpression.NotSet, null) },
            new Dictionary<EventType, RemovedWithJoinDefinition>());

        ProjectionIsRegistered(_projection with { Nested = new Dictionary<PropertyPath, ChildrenDefinition> { ["details"] = nested } });
    }

    async Task Because() => _result = await _resolver.GetFor(EventStore, Namespace, DefinitionObservedBy(ReadModelObserverType.Projection));

    [Fact] void should_include_uninitialized_roots() => _result.ShouldEqual(ReadModelInstanceVisibility.IncludeUninitialized);
}
