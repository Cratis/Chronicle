// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Graphs;
using Cratis.Chronicle.Storage.Graphs;
using Cratis.Chronicle.Storage.Neo4j;

namespace Cratis.Chronicle.Neo4j.Integration.for_GraphChangeApplication.given;

/// <summary>
/// The graph and the scenarios the batched application is held to the sequential one on.
/// </summary>
public static class Changesets
{
    /// <summary>
    /// Gets the number of random scenarios.
    /// </summary>
    public const int RandomScenarios = 20;

    static readonly long[] _generations = [0, 100, 100, 200];

    /// <summary>
    /// Gets the organization graph with a KNOWS edge from person to person.
    /// </summary>
    public static GraphDefinition Definition
    {
        get
        {
            var organization = GraphDefinitions.Organization;
            return organization with { Edges = [.. organization.Edges, new("KNOWS", "Person", "Person", null, GraphDefinitions.Schema(("since", "string")))] };
        }
    }

    /// <summary>
    /// Get the hand-written scenarios, one per hazard.
    /// </summary>
    /// <returns>The scenarios.</returns>
    public static IReadOnlyList<Scenario> Hazards()
    {
        var seed = new Step([N("p1"), N("g1"), N("g2"), N("p2"), Up(E("p1", "g1")), Up(V("p2", "g1", "v1"))], 5);
        return
        [
            new("a_delete_after_touch", [seed, new([Up(E("p1", "g2")), Del("p1", true)], 10)]),
            new("b_non_detach_delete_after_touch", [seed, new([Up(E("p1", "g2")), Del("g2", false)], 10)]),
            new("c_barrier_after_detach", [seed, new([Up(V("p1", "g1", "v9"))], 6, "other"), new([Del("p1", true), Del("g1", false)], 10)]),
            new("d_recreate", [seed, new([Del("p1", true), N("p1"), Up(E("p1", "g2"))], 10)]),
            new("e_replay_stale", [seed, new([Up(E("p1", "g1")), Up(E("p2", "g1")), N("p2")], 6, "owner", 100, 100)]),
            new("e_replay_stale_sets", [seed, new([Set(E("p1", "g1")), Set("p2"), Del("g1", false), Up(V("p2", "g1", "v1"))], 7, "owner", 100, 100)]),
            new("f_delete_then_upsert_edge", [seed, new([new DeleteEdge(E("p1", "g1")), Up(E("p1", "g1"))], 10)]),
            new("g_self_loop_then_delete", [new([Up(Knows("p1", "p1")), N("p1"), Del("p1", false)], 10)]),
            new("g_self_loop_stored", [new([N("p1"), Up(Knows("p1", "p1"))], 5), new([Del("p1", false)], 10)]),
            new("h_numeric_keys", [seed, new([new UpsertNode(new("Group", 7L), Props()), new UpsertNode(new("Group", 7.0), Props(("name", "seven"))), Up(new("MEMBER_OF", new("Person", "p1"), new("Group", 7.0))), new SetProperties(new NodeReference("Group", 7L), Props(("name", "x")))], 10), new([Del("p1", false)], 11)]),
            new("i_precedence", [seed, new([Up(E("p1", "g2")), Del("g2", false), new DeleteNode(new("Nope", "x"), false)], 10)]),
            new("i_unknown_label_first", [seed, new([N("p3"), new DeleteNode(new("Nope", "x"), false), Del("g1", false)], 10)]),
            new("k_edge_stays_deleted_after_recreate", [seed, new([N("p1"), N("g1"), Up(E("p1", "g1")), Del("p1", true), N("p1")], 10)]),
            new("l_nan_delete_after_valid_write", [new([N("p1"), new DeleteNode(new("Group", double.NaN), false), N("p2")], 10)]),
            new("l_nan_upsert_twice", [new([N("p1")], 5), new([new UpsertNode(new("Group", double.NaN), Props(("name", "a"))), new UpsertNode(new("Group", double.NaN), Props(("name", "b")))], 10)]),
            new("m_offsets_are_different_keys", [new([new UpsertNode(new("Group", new DateTimeOffset(2026, 1, 2, 3, 0, 0, TimeSpan.Zero)), Props(("name", "a"))), new UpsertNode(new("Group", new DateTimeOffset(2026, 1, 2, 5, 0, 0, TimeSpan.FromHours(2))), Props(("name", "b")))], 10)]),
            new("j_rejected_value", [new([N("p1")], 20), new([new SetProperties(new NodeReference("Person", "p1"), Props(("bad", new Dictionary<string, object>())))], 10), new([new SetProperties(new NodeReference("Person", "p1"), Props(("bad", new Dictionary<string, object>())))], 30)]),
            new("j_rejected_value_in_changeset", [new([N("p1")], 20), new([new UpsertNode(new("Person", "p1"), Props(("bad", new Dictionary<string, object>()))), new UpsertNode(new("Person", "p2"), Props(("bad", new Dictionary<string, object>())))], 10)])
        ];
    }

    /// <summary>
    /// Get the random scenarios.
    /// </summary>
    /// <returns>The scenarios, in the order of their seeds.</returns>
    public static IReadOnlyList<Scenario> Random() => [.. Enumerable.Range(0, RandomScenarios).Select(Random)];

    static Scenario Random(int index)
    {
        var random = new Random(6509 + index);
        var steps = new List<Step>();
        for (var i = 0; i < 15; i++)
        {
            var phase = i / 4;
            var owner = random.Next(4) == 0 ? "other" : "owner";
            var replay = owner == "owner" && phase is 1 or 3 ? _generations[phase] : (long?)null;
            var sequence = 10 + (phase * 20) + random.Next(-3, 4);
            steps.Add(new([.. Enumerable.Range(0, random.Next(1, 11)).Select(_ => Operation(random))], sequence, owner, _generations[phase], replay));
        }

        return new($"random_{6509 + index}", steps);
    }

    static GraphOperation Operation(Random random)
    {
        var person = $"p{random.Next(1, 5)}";
        var group = $"g{random.Next(1, 4)}";
        var edge = random.Next(3) switch
        {
            0 => E(person, group),
            1 => V(person, group, $"v{random.Next(1, 3)}"),
            _ => Knows(person, $"p{random.Next(1, 5)}")
        };
        return random.Next(7) switch
        {
            0 => new UpsertNode(new("Person", person), Props(("name", $"n{random.Next(100)}"))),
            1 => new UpsertNode(new("Group", group), Props(("name", $"n{random.Next(100)}"))),
            2 => new SetProperties(new NodeReference("Person", person), Props(("name", $"s{random.Next(100)}"))),
            3 => new DeleteNode(new(random.Next(2) == 0 ? "Person" : "Group", random.Next(2) == 0 ? person : group), random.Next(2) == 0),
            4 => new UpsertEdge(edge, edge.Type == "VISITED" ? Props(("count", (long)random.Next(5))) : Props()),
            5 => new SetProperties(edge, edge.Type == "VISITED" ? Props(("count", (long)random.Next(5))) : Props()),
            _ => new DeleteEdge(edge)
        };
    }

    static GraphOperation N(string key) => new UpsertNode(new(key.StartsWith('p') ? "Person" : "Group", key), Props(("name", $"name-{key}")));

    static GraphOperation Up(EdgeReference edge) => new UpsertEdge(edge, Props());

    static GraphOperation Set(string key) => new SetProperties(new NodeReference(key.StartsWith('p') ? "Person" : "Group", key), Props(("name", $"set-{key}")));

    static GraphOperation Set(EdgeReference edge) => new SetProperties(edge, Props());

    static GraphOperation Del(string key, bool detach) => new DeleteNode(new(key.StartsWith('p') ? "Person" : "Group", key), detach);

    static EdgeReference E(string person, string group) => new("MEMBER_OF", new("Person", person), new("Group", group));

    static EdgeReference V(string person, string group, string visit) => new("VISITED", new("Person", person), new("Group", group), visit);

    static EdgeReference Knows(string from, string to) => new("KNOWS", new("Person", from), new("Person", to));

    static Dictionary<string, object?> Props(params (string Name, object? Value)[] properties) => properties.ToDictionary(_ => _.Name, _ => _.Value);
}
