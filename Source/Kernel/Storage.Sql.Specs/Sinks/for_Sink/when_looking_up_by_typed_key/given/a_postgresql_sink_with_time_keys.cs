// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Npgsql;
using SqlSink = Cratis.Chronicle.Storage.Sql.Sinks.Sink;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;

/// <summary>
/// A read model with a date and time key, a join column, a counter and children, on PostgreSQL.
/// </summary>
/// <param name="fixture">The database container.</param>
[PerFactSpecificationLifecycle] // Facts run their own asynchronous operations, so each fact gets its own context.
public abstract class a_postgresql_sink_with_time_keys(PostgreSqlFixture fixture) : Specification
{
    protected const string Summer = "2024-07-01T12:00:00Z";
    protected const string Winter = "2024-01-15T12:00:00Z";
    protected const string Repeated = "2024-10-27T00:30:00Z";
    protected PostgreSqlSinkHarness _harness;
    protected ISink _sink;
    protected SqlCommandCapture _capture = new();

    protected static DateTime At(string instant) => DateTimeOffset.Parse(instant, CultureInfo.InvariantCulture).UtcDateTime;

    protected static Key KeyFor(DateTime instant) => new(instant, ArrayIndexers.NoIndexers);

    protected static PropertiesChanged<ExpandoObject> Set(string name, object value) =>
        new(new ExpandoObject(), [new PropertyDifference(name, null, value)]);

    protected static Joined Join(string name, object value) => JoinOn("joinId", "G", name, value);

    protected static Joined JoinOn(string property, object key, string name, object value) =>
        new(new ExpandoObject(), key, property, ArrayIndexers.NoIndexers, [Set(name, value)]);

    protected static ChildAdded AddChild(string id)
    {
        dynamic child = new ExpandoObject();
        child.id = id;
        return new ChildAdded((ExpandoObject)child, "children", "id", id, ArrayIndexers.NoIndexers);
    }

    protected static ChildRemovedFromAll RemoveChild(string id) => new("children", "id", id, ArrayIndexers.NoIndexers);

    protected async Task Arrange(
        string? zone,
        string connectionOptions = "",
        ILogger<SqlSink>? logger = null,
        Microsoft.EntityFrameworkCore.Diagnostics.IInterceptor[]? interceptors = null,
        IPostgreSqlDateTimeColumnGate? dateTimeColumnGate = null)
    {
        if (dateTimeColumnGate is null)
        {
            dateTimeColumnGate = Substitute.For<IPostgreSqlDateTimeColumnGate>();
            dateTimeColumnGate.IsReached().Returns(true);
        }

        var definition = new ReadModelDefinition(
            "time-keys",
            "time_keys",
            "Time keys",
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            "time-keys-projection",
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = Schema() },
            []);
        _harness = new()
        {
            Fixture = fixture,
            ConnectionOptions = connectionOptions,
            DateTimeColumnGate = dateTimeColumnGate,
            Logger = logger ?? Substitute.For<ILogger<SqlSink>>(),
            Interceptors = interceptors ?? [_capture]
        };
        _sink = _harness.CreateSink(definition);
        if (zone is not null)
        {
            await SetDatabaseTimeZone(zone);
        }
    }

    protected Task CreateLegacyTable() => Execute(
        "CREATE TABLE time_keys (" +
        "id timestamp without time zone PRIMARY KEY, \"joinId\" text, count integer, " +
        "at timestamp without time zone, amount numeric, children jsonb, " +
        "\"__lastHandledEventSequenceNumber\" bigint, __initialized boolean NOT NULL DEFAULT TRUE)");

    protected async Task SetDatabaseTimeZone(string zone)
    {
        await Execute($"DO $$ BEGIN EXECUTE format('ALTER DATABASE %I SET timezone = %L', current_database(), '{zone}'); END $$");
        await using var connection = new NpgsqlConnection(_harness.ConnectionString);
        NpgsqlConnection.ClearPool(connection);
    }

    static JsonSchema Schema() => JsonSchema.FromJson(
        """
        {
          "type": "object",
          "properties": {
            "id": { "type": "string", "format": "date-time" },
            "joinId": { "type": "string" },
            "count": { "type": "integer", "format": "int32" },
            "at": { "type": "string", "format": "date-time" },
            "amount": { "type": "number", "format": "decimal" },
            "children": { "type": "array", "items": { "type": "object", "properties": { "id": { "type": "string" } } } }
          }
        }
        """);

    protected Task Apply(DateTime key, ulong sequenceNumber, params Change[] changes) => Apply(key, sequenceNumber, SinkWriteMode.Always, changes);

    protected async Task Apply(DateTime key, ulong sequenceNumber, SinkWriteMode mode, params Change[] changes) =>
        await _sink.ApplyChanges(KeyFor(key), new FixedChangeset(changes), sequenceNumber, mode);

    protected async Task<object?> Read(DateTime key, string property)
    {
        var row = await _sink.FindOrDefault(KeyFor(key));
        return row is null ? null : ((IDictionary<string, object?>)row)[property];
    }

    protected async Task Execute(string sql)
    {
        await using var connection = new NpgsqlConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
#pragma warning disable CA2100 // Specification-owned statement.
        command.CommandText = sql;
#pragma warning restore CA2100
        await command.ExecuteNonQueryAsync();
    }

    /// <summary>
    /// The counter, join column and number of children of every row, ordered by the stored key.
    /// </summary>
    /// <returns>One line per row.</returns>
    protected async Task<string> Stored()
    {
        await using var connection = new NpgsqlConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = """SELECT coalesce(string_agg(concat_ws(':', coalesce(count, 0), "joinId", coalesce(json_array_length(children::json), 0)), ';' ORDER BY id), '') FROM time_keys""";
        return (string)(await command.ExecuteScalarAsync())!;
    }

    /// <summary>
    /// Two joined rows, the last of which is stored in the repeated hour.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task ArrangeTwoRowsWithTheLastInTheRepeatedHour()
    {
        await CreateLegacyTable();
        await Apply(At(Winter), 1, Set("joinId", "G"), AddChild("c1"));
        await Apply(At(Summer), 2, Set("joinId", "G"), AddChild("c1"));
        await Execute("UPDATE time_keys SET id = '2024-10-27 02:30:00' WHERE id = '2024-07-01 14:00:00'");
    }

    void Destroy() => _harness?.Dispose();
}
