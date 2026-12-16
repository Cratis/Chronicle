// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Globalization;
using Cratis.Chronicle.Concepts.Graphs;
using Cratis.Chronicle.Neo4j.Integration.for_GraphChangeApplication.given;
using Cratis.Chronicle.Neo4j.Integration.given;
using Cratis.Chronicle.Storage.Graphs;
using Cratis.Chronicle.Storage.Neo4j;
using Neo4j.Driver;
using context = Cratis.Chronicle.Neo4j.Integration.for_GraphChangeApplication.when_applying_changesets_in_batches.context;

namespace Cratis.Chronicle.Neo4j.Integration.for_GraphChangeApplication;

/// <summary>
/// The batched application leaves the database as the sequential application it replaced: the same properties, bookkeeping included,
/// and the same exception, for hand-written hazards and for seeded random changesets that redeliver, arrive late and replay.
/// </summary>
/// <param name="context">The context the facts assert against.</param>
[Collection(Neo4jCollection.Name)]
public class when_applying_changesets_in_batches(context context) : Neo4jGiven<context>(context)
{
    public class context(Neo4jFixture fixture) : a_graph(fixture)
    {
        public List<string> Mismatches = [];
        public List<string> Outcomes = [];
        public Dictionary<string, int> Written = [];

        async Task Because()
        {
            var definition = Changesets.Definition;
            // Keep only two databases open in PerNamespace mode, rather than a pair for every scenario.
            var batched = NewNamespace();
            var sequential = NewNamespace();
            await CreateSink(definition, batched).EnsureSchema();
            await CreateSink(definition, sequential).EnsureSchema();

            foreach (var scenario in Changesets.Hazards().Concat(Changesets.Random()))
            {
                var largest = 0;
                for (var i = 0; i < scenario.Steps.Count; i++)
                {
                    var step = scenario.Steps[i];
                    var first = await Apply(definition, batched, step, true);
                    var second = await Apply(definition, sequential, step, false);
                    var dumps = (await Dump(batched), await Dump(sequential));
                    largest = Math.Max(largest, dumps.Item1.Count);
                    Outcomes.Add(first);
                    if (first != second || !dumps.Item1.SequenceEqual(dumps.Item2))
                    {
                        Mismatches.Add($"{scenario.Name} step {i}: batched {first}, sequential {second}\nbatched:\n{string.Join('\n', dumps.Item1)}\nsequential:\n{string.Join('\n', dumps.Item2)}");
                        break;
                    }
                }

                Written[scenario.Name] = largest;
                await ClearGraph(batched);
                await ClearGraph(sequential);
            }
        }

        Task ClearGraph(string @namespace) => Read($"MATCH (n){NamespaceFilter("n")} DETACH DELETE n", Parameters(@namespace), @namespace);

        async Task<string> Apply(GraphDefinition definition, string @namespace, Step step, bool batched)
        {
            var cypher = new GraphCypher(definition, IsSingleDatabase ? @namespace : null);
            await using var session = Server.Driver.AsyncSession(_ => _.WithDatabase(DatabaseOf(@namespace)));
            try
            {
                await session.ExecuteWriteAsync(async transaction =>
                {
                    if (batched)
                    {
                        await new GraphChangeApplication(definition, cypher, transaction, step.Owner, step.Sequence, step.Generation, step.ReplayGeneration).Apply(step.Operations);
                        return;
                    }

                    var reference = new SequentialGraphChangeApplication(definition, cypher, transaction, step.Owner, step.Sequence, step.Generation, step.ReplayGeneration);
                    foreach (var operation in step.Operations) await reference.Apply(operation);
                });
                return "ok";
            }
            catch (Exception ex)
            {
                return ex.GetType().Name;
            }
        }

        async Task<List<string>> Dump(string @namespace)
        {
            var filter = IsSingleDatabase ? " WHERE n.`_namespace` = $namespace" : string.Empty;
            var parameters = Parameters(@namespace);
            var lines = new List<string>();
            var nodes = await Read($"MATCH (n){filter} RETURN labels(n)[0] AS label, properties(n) AS properties", parameters, @namespace);
            lines.AddRange(nodes.Select(_ => $"node {_["label"]} {Render(_["properties"].As<IReadOnlyDictionary<string, object>>())}"));
            var edges = await Read(
                $"MATCH (s)-[r]->(t){filter.Replace("n.", "s.", StringComparison.Ordinal)} RETURN type(r) AS type, labels(s)[0] AS sl, coalesce(s.personId, s.groupId) AS sk, labels(t)[0] AS tl, coalesce(t.personId, t.groupId) AS tk, properties(r) AS properties",
                parameters,
                @namespace);
            lines.AddRange(edges.Select(_ => $"edge {_["type"]} {_["sl"]}/{Value(_["sk"])} -> {_["tl"]}/{Value(_["tk"])} {Render(_["properties"].As<IReadOnlyDictionary<string, object>>())}"));
            lines.Sort(StringComparer.Ordinal);
            return lines;
        }

        static string Render(IReadOnlyDictionary<string, object> properties) =>
            string.Join(", ", properties.Where(_ => _.Key != "_namespace").OrderBy(_ => _.Key, StringComparer.Ordinal).Select(_ => $"{_.Key}={Value(_.Value)}"));

        static string Value(object? value) => value switch
        {
            null => "null",
            string text => $"s:{text}",
            IEnumerable list => $"[{string.Join(',', list.Cast<object?>().Select(Value))}]",
            _ => $"{value.GetType().Name}:{Convert.ToString(value, CultureInfo.InvariantCulture)}"
        };
    }

    [Fact] void should_produce_the_same_outcomes_and_graph_as_the_sequential_application() => Context.Mismatches.ShouldBeEmpty();
    [Fact] void should_refuse_some_changesets() => Context.Outcomes.ShouldContain(nameof(NodeStillHasEdges));
    [Fact] void should_have_written_something_in_every_scenario() => Context.Written.Where(_ => _.Value == 0).ShouldBeEmpty();
}
