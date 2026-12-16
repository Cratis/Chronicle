// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Graphs;
using Cratis.Chronicle.Storage.Graphs;

namespace Cratis.Chronicle.Storage.Neo4j.for_GraphCypher;

public class when_reading_a_node : Specification
{
    CypherStatement _properties;
    CypherStatement _withEdgeCount;

    void Because()
    {
        var cypher = new GraphCypher(
            new GraphDefinition("people", [new("Person", "id", GraphDefinitions.Schema(("id", "string")))], []),
            null);
        var node = new NodeReference("Person", "p1");
        _properties = cypher.ReadNode(node);
        _withEdgeCount = cypher.ReadNodeWithEdgeCount(node);
    }

    [Fact] void should_not_request_the_degree_by_default() => _properties.Text.ShouldNotContain("COUNT");
    [Fact] void should_request_the_degree_when_asked() => _withEdgeCount.Text.ShouldContain("COUNT");
}
