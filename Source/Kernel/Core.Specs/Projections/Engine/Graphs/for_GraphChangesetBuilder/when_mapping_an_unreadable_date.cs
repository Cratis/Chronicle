// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections.Graphs;
using Cratis.Chronicle.Projections.Engine.Graphs.for_GraphProjectionPlanFactory.given;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Projections.Engine.Graphs.for_GraphChangesetBuilder;

public class when_mapping_an_unreadable_date : a_plan_factory
{
    GraphChangeset _changeset;

    async Task Because()
    {
        var graph = Graph;
        graph.GetNode("Person").Schema.Properties["day"] = new JsonSchemaProperty { Type = JsonObjectType.String, Format = "date" };
        graph.GetEdge("MEMBER_OF").Schema.Properties["since"].Format = "date";
        var nodes = Nodes("Person", NodeFrom("Registered+1", ("day", "day"))).Nodes;
        var edge = new GraphEdgeProjectionDefinition(
            new Dictionary<string, GraphEdgeFromDefinition> { ["Registered+1"] = new("personId", "groupId", null, new Dictionary<string, string> { ["since"] = "day" }) },
            new Dictionary<string, GraphEdgeRemovedWithDefinition>());
        var definition = new GraphProjectionDefinition(nodes, Edges("MEMBER_OF", edge).Edges);
        var plan = _factory.Create("organization", definition, graph);
        var @event = AppendedEvent.EmptyWithEventType(new("Registered", 1));
        var content = (IDictionary<string, object?>)@event.Content;
        content["personId"] = "person";
        content["groupId"] = "group";
        content["day"] = "not-a-date";

        _changeset = await new GraphChangesetBuilder(plan, Substitute.For<IGraphSink>(), "organization").Build(@event);
    }

    [Fact] void should_write_null_to_the_node_property() => _changeset.Operations.OfType<UpsertNode>().Single().Properties["day"].ShouldBeNull();
    [Fact] void should_write_null_to_the_edge_property() => _changeset.Operations.OfType<UpsertEdge>().Single().Properties["since"].ShouldBeNull();
}
