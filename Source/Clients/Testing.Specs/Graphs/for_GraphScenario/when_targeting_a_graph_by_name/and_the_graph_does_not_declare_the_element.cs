// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Testing.Graphs.for_GraphScenario.when_targeting_a_graph_by_name;

public class and_the_graph_does_not_declare_the_element : Specification
{
    GraphScenario _scenario;
    Exception _nodeError;
    Exception _edgeError;

    async Task Because()
    {
        _scenario = new GraphScenario();
        var housing = _scenario.InGraph("Housing");
        _nodeError = await Catch.Exception(() => housing.SeedNode(nameof(ScenarioPerson), Guid.NewGuid()));
        _edgeError = await Catch.Exception(() => housing.Edges<ScenarioMemberOf>());
    }

    void Destroy() => _scenario.Dispose();

    [Fact] void should_not_fall_back_to_the_graph_declaring_the_node() => _nodeError.ShouldBeOfExactType<GraphDoesNotDeclareElement>();
    [Fact] void should_not_fall_back_to_the_graph_declaring_the_edge() => _edgeError.ShouldBeOfExactType<GraphDoesNotDeclareElement>();
}
