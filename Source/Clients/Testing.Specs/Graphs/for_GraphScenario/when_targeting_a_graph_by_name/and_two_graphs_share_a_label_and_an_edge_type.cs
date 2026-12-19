// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Census = Cratis.Chronicle.Testing.Graphs.for_GraphScenario.Census;
using Housing = Cratis.Chronicle.Testing.Graphs.for_GraphScenario.Housing;

namespace Cratis.Chronicle.Testing.Graphs.for_GraphScenario.when_targeting_a_graph_by_name;

public class and_two_graphs_share_a_label_and_an_edge_type : Specification
{
    const string Resident = "00000000-0000-0000-0000-00000000000a";
    const string Neighbour = "00000000-0000-0000-0000-00000000000b";
    const string CensusOnly = "00000000-0000-0000-0000-00000000000c";

    GraphScenario _scenario;
    Housing.Resident? _housingResident;
    Census.Resident? _censusResident;
    Housing.Resident? _censusOnlyInHousing;
    Housing.NeighbourOf? _housingEdge;
    Census.NeighbourOf? _censusEdge;
    IReadOnlyList<Census.NeighbourOf> _censusEdges;
    IReadOnlyList<Housing.NeighbourOf> _housingEdges;
    IReadOnlyList<Census.Resident> _censusResidents;
    IReadOnlyList<Housing.Resident> _housingResidents;

    async Task Because()
    {
        _scenario = new GraphScenario();
        var housing = _scenario.InGraph("Housing");
        var census = _scenario.InGraph("Census");

        // Seed the graph registered later first, so the outcome does not depend on registration order.
        await census.SeedNode(nameof(Census.Resident), Resident, Properties(Resident, "Census Ada"));
        await census.SeedNode(nameof(Census.Resident), CensusOnly, Properties(CensusOnly, "Census only"));
        await housing.SeedNode(nameof(Housing.Resident), Resident, Properties(Resident, "Housing Ada"));
        await census.SeedNode(nameof(Census.Resident), Neighbour, Properties(Neighbour, "Census Grace"));
        await housing.SeedNode(nameof(Housing.Resident), Neighbour, Properties(Neighbour, "Housing Grace"));
        await census.SeedEdge("NEIGHBOUR_OF", Resident, Neighbour, properties: new Dictionary<string, object?> { ["street"] = "Census Street" });
        await housing.SeedEdge("NEIGHBOUR_OF", Resident, Neighbour, properties: new Dictionary<string, object?> { ["street"] = "Housing Street" });

        _housingResident = await housing.Node<Housing.Resident>(Resident);
        _censusResident = await census.Node<Census.Resident>(Resident);
        _censusOnlyInHousing = await housing.Node<Housing.Resident>(CensusOnly);
        _housingEdge = await housing.Edge<Housing.NeighbourOf>(Resident, Neighbour);
        _censusEdge = await census.Edge<Census.NeighbourOf>(Resident, Neighbour);
        _censusEdges = await census.Edges<Census.NeighbourOf>();
        _housingEdges = await housing.Edges<Housing.NeighbourOf>();
        _censusResidents = await census.Nodes<Census.Resident>();
        _housingResidents = await housing.Nodes<Housing.Resident>();
    }

    void Destroy() => _scenario.Dispose();

    static Dictionary<string, object?> Properties(string key, string name) => new() { ["residentId"] = key, ["name"] = name };

    [Fact] void should_read_the_node_seeded_in_the_first_graph() => _housingResident!.Name.ShouldEqual("Housing Ada");
    [Fact] void should_read_the_node_seeded_in_the_second_graph() => _censusResident!.Name.ShouldEqual("Census Ada");
    [Fact] void should_leave_the_other_graph_without_the_node() => _censusOnlyInHousing.ShouldBeNull();
    [Fact] void should_read_the_edge_seeded_in_the_first_graph() => _housingEdge!.Street.ShouldEqual("Housing Street");
    [Fact] void should_read_the_edge_seeded_in_the_second_graph() => _censusEdge!.Street.ShouldEqual("Census Street");
    [Fact] void should_list_only_the_edge_of_the_first_graph() => _housingEdges.Select(_ => _.Street).ShouldContainOnly("Housing Street");
    [Fact] void should_list_only_the_edge_of_the_second_graph() => _censusEdges.Select(_ => _.Street).ShouldContainOnly("Census Street");
    [Fact] void should_list_only_the_nodes_of_the_first_graph() => _housingResidents.Select(_ => _.Name).ShouldContainOnly("Housing Ada", "Housing Grace");
    [Fact] void should_list_only_the_nodes_of_the_second_graph() => _censusResidents.Select(_ => _.Name).ShouldContainOnly("Census Ada", "Census Grace", "Census only");
}
