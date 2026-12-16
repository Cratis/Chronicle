// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Neo4j.for_GraphCypher;

public class when_reading_nodes_in_a_batch : given.a_cypher_generator
{
    CypherStatement _withEdges;
    CypherStatement _propertiesOnly;

    void Because()
    {
        _withEdges = _cypher.ReadNodeBatch("Person", ["a"]);
        _propertiesOnly = _cypher.ReadNodeBatch("Person", ["a"], withEdges: false);
    }

    [Fact] void should_count_edges_by_default() => _withEdges.Text.ShouldContain("AS edges");
    [Fact] void should_not_count_edges_when_not_asked() => _propertiesOnly.Text.ShouldNotContain("edges");
    [Fact] void should_still_return_the_properties_when_not_counting() => _propertiesOnly.Text.ShouldContain("properties(n) AS properties");
}
