// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Graphs;
using Neo4j.Driver;

namespace Cratis.Chronicle.Storage.Neo4j.for_GraphChangeApplication;

public class when_applying_many_operations : Specification
{
    List<string> _statementsForOne;
    List<IDictionary<string, object>> _parametersForOne;
    List<string> _statementsForFifty;
    List<IDictionary<string, object>> _parametersForFifty;

    async Task Because()
    {
        (_statementsForOne, _parametersForOne) = await Apply(1);
        (_statementsForFifty, _parametersForFifty) = await Apply(50);
    }

    [Fact] void should_issue_as_many_statements_for_fifty_as_for_one() => _statementsForFifty.Count.ShouldEqual(_statementsForOne.Count);
    [Fact] void should_issue_four_reads_and_four_writes() => _statementsForFifty.Count.ShouldEqual(8);
    [Fact] void should_write_every_person_in_one_statement() => Rows(_statementsForFifty, _parametersForFifty, "MERGE (n:`Person`").ShouldEqual(50);
    [Fact] void should_write_every_group_in_one_statement() => Rows(_statementsForFifty, _parametersForFifty, "MERGE (n:`Group`").ShouldEqual(50);

    static int Rows(List<string> statements, List<IDictionary<string, object>> parameters, string fragment) =>
        ((IList<Dictionary<string, object>>)parameters[statements.FindIndex(_ => _.Contains(fragment, StringComparison.Ordinal))]["rows"]).Count;

    static async Task<(List<string> Statements, List<IDictionary<string, object>> Parameters)> Apply(int count)
    {
        var statements = new List<string>();
        var parameters = new List<IDictionary<string, object>>();
        var transaction = Substitute.For<IAsyncQueryRunner>();
        transaction.RunAsync(Arg.Do<string>(statements.Add), Arg.Do<IDictionary<string, object>>(parameters.Add)).Returns(Substitute.For<IResultCursor>());
        var application = new GraphChangeApplication(GraphDefinitions.Organization, new(GraphDefinitions.Organization, null), transaction, "owner", 1, 0, null);
        await application.Apply(Enumerable.Range(1, count).SelectMany(Operations).ToList());
        return (statements, parameters);
    }

    static IEnumerable<GraphOperation> Operations(int i)
    {
        var person = new NodeReference("Person", $"p{i}");
        var group = new NodeReference("Group", $"g{i}");
        var properties = new Dictionary<string, object?> { ["name"] = $"n{i}" };
        yield return new UpsertNode(person, properties);
        yield return new UpsertNode(group, properties);
        yield return new UpsertEdge(new EdgeReference("MEMBER_OF", person, group), new Dictionary<string, object?>());
        yield return new UpsertEdge(new EdgeReference("VISITED", person, group, $"v{i}"), new Dictionary<string, object?>());
        yield return new SetProperties(person, properties);
        yield return new DeleteEdge(new EdgeReference("VISITED", person, group, $"x{i}"));
    }
}
