// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using System.Dynamic;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Data.SqlClient;
using Microsoft.Data.Sqlite;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink;

public abstract class when_narrowing_scalar_child_candidates : Specification
{
    const string Table = "scalar_child_candidates";
    const string Sku = "sku-1";
    static readonly Guid _guid = Guid.Parse("ac0ef349-d07d-4a70-af32-791a23883df4");
    static readonly Lookup[] _lookups =
    [
        new("[children]", "id", 42),
        new("[children]", "id", Sku),
        new("[children]", "id", _guid),
        new("[children]", "id", true),
        new("[children]", "id", new IntKey(42)),
        new("[children]", "Id", 42),
        new("[children]", "id", null),
        new("[groups].[items]", "id", 42)
    ];

    readonly SqlReadCapture _capture = new();
    readonly List<DiscoveryResult> _discoveries = [];
    readonly List<JoinResult> _joins = [];
    readonly List<RemovalResult> _removals = [];
    ISqlSinkHarness _harness;
    ISink _sink;
    bool _containsLiteral;

    protected abstract ISqlSinkHarness CreateHarness(SqlReadCapture capture);

    async Task Establish()
    {
        _harness = CreateHarness(_capture);
        var schema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{
                "id":{"type":"string"},"name":{"type":"string"},
                "children":{"type":"array","items":{"type":"object","properties":{
                    "id":{},"position":{"type":"integer"},"active":{"type":"boolean"},"label":{"type":"string"},"code":{"type":"string"}
                }}},
                "groups":{"type":"array","items":{"type":"object","properties":{
                    "id":{},"items":{"type":"array","items":{"type":"object","properties":{"id":{}}}}
                }}}
            }}
            """);
        _sink = _harness.CreateSink(new ReadModelDefinition(Table, Table, Table, ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection, Table, SinkDefinition.None, new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, []));
        foreach (var (id, children, groups) in SeedRows())
        {
            await Apply(id, Changes(new("name", null, "initial"), new("children", null, children), new("groups", null, groups)), 1);
        }
    }

    async Task Because()
    {
        var sequence = 100UL;
        foreach (var lookup in _lookups)
        {
            var before = await ReadStoredRows();
            _discoveries.Add(await Discover(lookup, before));
            if (lookup.Value is not null)
            {
                var name = $"joined-{sequence}";
                await Apply("r15", new Joined(new ExpandoObject(), lookup.Value, lookup.Path, ArrayIndexers.NoIndexers, [Changes(new PropertyDifference("name", null, name))]), sequence);
                var joined = (await ReadStoredRows()).Where(row => row.Name == name).Select(row => row.Id).Order(StringComparer.Ordinal).ToArray();
                _joins.Add(new(FindOracle(before, lookup, lookup.Value), joined));
            }
            _containsLiteral |= _capture.Commands.Any(command => command.Contains(Sku, StringComparison.Ordinal));
            sequence++;
        }

        foreach (var lookup in _lookups.Take(2))
        {
            var before = await ReadStoredRows();
            var previous = before.ToDictionary(row => row.Id, row => row.Children);
            var expected = RemovalOracle(before, lookup);
            _capture.Clear();
            await Apply("r15", lookup.AsRemoval(), sequence++);
            _containsLiteral |= _capture.Commands.Any(command => command.Contains(Sku, StringComparison.Ordinal));
            var removed = (await ReadStoredRows()).Where(row => row.Children != previous[row.Id]).Select(row => row.Id).Order(StringComparer.Ordinal).ToArray();
            _removals.Add(new(expected, removed));
        }
    }

    async Task<DiscoveryResult> Discover(Lookup lookup, StoredRow[] before)
    {
        _capture.Clear();
        var found = await _sink.FindKeysHoldingChild(lookup.AsRemoval());
        var keys = found.Select(key => key.Value.ToString()!).Order(StringComparer.Ordinal).ToArray();
        var candidates = _capture.ReaderRowsFor(Table);
        var findMatches = true;
        if (lookup.Value is not null)
        {
            var expected = FindOracle(before, lookup, lookup.Value);
            var root = await _sink.TryFindRootKeyByChildValue(lookup.Path, lookup.Value);
            findMatches = root.TryGetValue(out var key) ? expected.Contains(key.Value.ToString()) : expected.Length == 0;
        }
        return new(RemovalOracle(before, lookup), keys, findMatches, candidates, _capture.Rows);
    }

    /// <summary>
    /// Reads raw documents directly so the oracle does not exercise a sink candidate query.
    /// </summary>
    async Task<StoredRow[]> ReadStoredRows()
    {
        var type = _harness.ConnectionString.GetDatabaseType();
        await using DbConnection connection = type switch
        {
            DatabaseType.SqlServer => new SqlConnection(_harness.ConnectionString),
            DatabaseType.PostgreSql => new NpgsqlConnection(_harness.ConnectionString),
            _ => new SqliteConnection(_harness.ConnectionString)
        };
        string Delimit(string name) => type == DatabaseType.SqlServer ? $"[{name}]" : $"\"{name}\"";
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Only provider-delimited test fixture identifiers enter the query.
        command.CommandText = $"SELECT {Delimit("id")}, {Delimit("name")}, {Delimit("children")}, {Delimit("groups")} FROM {Delimit(Table)}";
#pragma warning restore CA2100
        await using var reader = await command.ExecuteReaderAsync();
        var rows = new List<StoredRow>();
        while (await reader.ReadAsync())
        {
            rows.Add(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3)));
        }
        return [.. rows];
    }

    async Task Apply(string id, Change change, ulong sequence)
    {
        var changeset = Substitute.For<IChangeset<AppendedEvent, ExpandoObject>>();
        changeset.Changes.Returns([change]);
        await _sink.ApplyChanges(new Key(id, ArrayIndexers.NoIndexers), changeset, sequence);
    }

    static string[] FindOracle(StoredRow[] rows, Lookup lookup, object value)
    {
        var path = lookup.Path.Segments.ToArray();
        return [.. rows.Where(row => JsonColumnSearch.TryFindValueInDeserialized(row.Document(lookup), path, 1, value)).Select(row => row.Id).Order(StringComparer.Ordinal)];
    }

    static string[] RemovalOracle(StoredRow[] rows, Lookup lookup)
    {
        var removal = new ChildRemoval(lookup.Children.Segments.ToArray(), lookup.Identifier, lookup.Value);
        return [.. rows.Where(row => ChildCollectionRemovals.RemoveChildrenFromPath(row.Document(lookup), 1, removal)).Select(row => row.Id).Order(StringComparer.Ordinal)];
    }

    static PropertiesChanged<ExpandoObject> Changes(params PropertyDifference[] differences) => new(new ExpandoObject(), differences);

    static IEnumerable<(string Id, List<object> Children, List<object> Groups)> SeedRows()
    {
        yield return ("r01", [Doc(("id", 42), ("position", 1), ("active", true))], []);
        yield return ("r02", [Doc(("id", "42"), ("position", 2))], []);
        yield return ("r03", [Doc(("id", 42.0m))], []);
        yield return ("r04", [Doc(("id", 7), ("position", 42), ("active", true))], []);
        yield return ("r05", [Doc(("id", "x"), ("label", "42"), ("code", Sku), ("position", 5))], []);
        yield return ("r06", [Doc(("id", Sku), ("position", 3))], []);
        yield return ("r07", [Doc(("id", _guid.ToString("D")))], []);
        yield return ("r08", [Doc(("id", _guid.ToString("D").ToUpperInvariant()))], []);
        yield return ("r09", [Doc(("id", true))], []);
        yield return ("r10", [Doc(("Id", 42)), Doc(("ID", Sku))], []);
        yield return ("r11", [new List<object> { Doc(("id", 42)) }], []);
        yield return ("r12", [42, Sku], []);
        yield return ("r13", [Doc(("id", """{"id":42}""")), Doc(("id", "[42]"))], []);
        yield return ("r14", [Doc(("id", null), ("position", 42))], []);
        yield return ("r15", [], []);
        yield return ("r16", [Doc(("id", Doc(("value", 42))))], []);
        yield return ("r17", [Doc(("id", "y"), ("meta", Doc(("id", 42))))], []);
        yield return ("g1", [], [Doc(("items", new List<object> { Doc(("id", 42)) }))]);
        yield return ("g2", [], [Doc(("id", 42), ("items", new List<object> { Doc(("id", 7)) }))]);
    }

    static ExpandoObject Doc(params (string Name, object? Value)[] properties)
    {
        var document = new ExpandoObject();
        foreach (var (name, value) in properties)
        {
            ((IDictionary<string, object?>)document).Add(name, value);
        }
        return document;
    }

    void Destroy() => _harness.Dispose();

    [Fact] public void should_discover_the_same_keys_as_a_full_scan() => _discoveries.ForEach(result => result.Keys.ShouldEqual(result.Expected));
    [Fact] public void should_find_a_root_if_and_only_if_the_full_scan_finds_one() => _discoveries.TrueForAll(result => result.FindMatches).ShouldBeTrue();
    [Fact] public void should_join_the_same_rows_as_a_full_scan() => _joins.ForEach(result => result.Rows.ShouldEqual(result.Expected));
    [Fact] public void should_remove_from_the_same_rows_as_a_full_scan() => _removals.ForEach(result => result.Rows.ShouldEqual(result.Expected));
    [Fact] public void should_read_only_identity_path_candidates() => _discoveries.Select(result => result.Candidates).ShouldEqual(new[] { 5, 7, 7, 6, 5, 2, 19, 1 });
    [Fact] public void should_parameterize_the_key() => _containsLiteral.ShouldBeFalse();

    protected void ConfirmNoMaterialization() => _discoveries.Select(result => result.Entities).ShouldEqual(new int[_lookups.Length]);

    record IntKey(int Value) : ConceptAs<int>(Value);
    record Lookup(PropertyPath Children, PropertyPath Identifier, object? Value)
    {
        public PropertyPath Path => PropertyPath.CreateFrom([.. Children.Segments, .. Identifier.Segments]);

        public ChildRemovedFromAll AsRemoval() => new(Children, Identifier, Value!, ArrayIndexers.NoIndexers);
    }
    record StoredRow(string Id, string Name, string Children, string Groups)
    {
        public object? Document(Lookup lookup) => JsonColumnDocuments.DeserializeJsonColumn(lookup.Children.Segments.First().Value == "groups" ? Groups : Children);
    }
    record DiscoveryResult(string[] Expected, string[] Keys, bool FindMatches, int Candidates, int Entities);
    record JoinResult(string[] Expected, string[] Rows);
    record RemovalResult(string[] Expected, string[] Rows);
}
