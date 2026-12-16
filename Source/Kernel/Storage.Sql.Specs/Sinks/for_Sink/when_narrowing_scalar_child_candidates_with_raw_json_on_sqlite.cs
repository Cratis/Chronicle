// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink;

public class when_narrowing_scalar_child_candidates_with_raw_json_on_sqlite : Specification
{
    const string Table = "raw_scalar_child_candidates";
    static readonly (string Id, string Children)[] _documents =
    [
        ("double", """[{"id":2.5}]"""),
        ("five", """[{"id":5E0}]"""),
        ("hundred", """[{"id":1E2}]"""),
        ("scalar", "313"),
        ("escaped", """[{"it\u0065m_list":[[{"id":"needle"}]]}]"""),
        ("parent-scalar", """[{"item_list":"parent-value"}]"""),
        ("array-scalar", """[{"item_list":[["array-value"]]}]"""),
        ("off-path", """
            [{"Item_list":{"id":"needle"}},{"item_list[0]":{"id":"needle"}},{"item_listing":{"id":"needle"}},
             {"item_list":{"Id":"needle","noise":{"id":"needle"}}},{"item_list":{"id":["needle"]}}]
            """)
    ];
    static readonly (string Path, object Value, string Id, int Rows)[] _lookups =
    [
        ("[children].id", 2.5d, "double", 4),
        ("[children].id", 5, "five", 3),
        ("[children].id", 100, "hundred", 3),
        ("[children].id", 313, "scalar", 4),
        ("[children].item_list.id", "needle", "escaped", 1),
        ("[children].item_list.id", "parent-value", "parent-scalar", 1),
        ("[children].item_list.id", "array-value", "array-scalar", 1)
    ];

    readonly SqlReadCapture _capture = new();
    readonly List<string?> _keys = [];
    readonly List<int> _rows = [];
    SqlSinkHarness _harness;
    ISink _sink;

    async Task Establish()
    {
        _harness = new SqlSinkHarness { Interceptors = [_capture] };
        var schema = await JsonSchema.FromJsonAsync("""
            {"type":"object","properties":{"id":{"type":"string"},"children":{"type":"array","items":{}}}}
            """);
        _sink = _harness.CreateSink(new ReadModelDefinition(Table, Table, Table, ReadModelOwner.Client, ReadModelSource.Code, ReadModelObserverType.Projection, Table, SinkDefinition.None, new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = schema }, []));
        await _sink.PrepareInitialRun();

        // Write the JSON verbatim so serialization cannot change the exponent or key spelling.
        await using var connection = new SqliteConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"INSERT INTO {Table} (id, children, __initialized) VALUES ($id, $children, 1)";
        var id = command.Parameters.Add("$id", SqliteType.Text);
        var children = command.Parameters.Add("$children", SqliteType.Text);
        foreach (var document in _documents)
        {
            id.Value = document.Id;
            children.Value = document.Children;
            await command.ExecuteNonQueryAsync();
        }
    }

    async Task Because()
    {
        foreach (var (path, value, _, _) in _lookups)
        {
            _capture.Clear();
            var root = await _sink.TryFindRootKeyByChildValue(path, value);
            _keys.Add(root.TryGetValue(out var key) ? key.Value.ToString() : null);
            _rows.Add(_capture.ReaderRowsFor(Table));
        }
    }

    void Destroy() => _harness.Dispose();

    [Fact] void should_find_each_matching_root() => _keys.ShouldEqual(_lookups.Select(lookup => lookup.Id));
    [Fact] void should_only_read_rows_with_eligible_scalar_candidates() => _rows.ShouldEqual(_lookups.Select(lookup => lookup.Rows));
}
