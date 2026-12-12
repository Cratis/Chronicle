// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

[Collection(SqlServerCollection.Name)]
public class when_writing_with_the_sql_server_correlation_index(SqlServerFixture fixture) : given.a_sql_server_correlation_sequence(fixture)
{
    /// <summary>
    /// The session options a write to an indexed computed column needs. ARITHABORT is left out: SqlClient sessions run with
    /// it off, and at compatibility level 90 or higher ANSI_WARNINGS ON implies it. The older kernel's insert proves SQL
    /// Server accepts such a session.
    /// </summary>
    const string SessionOptions = "SELECT CONCAT(CAST(SESSIONPROPERTY('ANSI_NULLS') AS int), CAST(SESSIONPROPERTY('ANSI_PADDING') AS int), CAST(SESSIONPROPERTY('ANSI_WARNINGS') AS int)," +
        " CAST(SESSIONPROPERTY('CONCAT_NULL_YIELDS_NULL') AS int), CAST(SESSIONPROPERTY('QUOTED_IDENTIFIER') AS int)," +
        " CAST(SESSIONPROPERTY('NUMERIC_ROUNDABORT') AS int)) AS Value";
    const string IndexCount = "SELECT CAST(COUNT(*) AS nvarchar(10)) AS Value FROM sys.indexes WHERE object_id = OBJECT_ID('{table}') AND name = 'IX_{table}_correlationId'";

    readonly CorrelationId _older = CorrelationId.New();
    bool _ensured;
    string[] _indexCount = [];
    string[] _options = [];
    int _olderWriterMatches;
    int _olderWriterRows;

    async Task Because()
    {
        await Append(1, CorrelationId.New());
        await using var context = _host!.CreateContext();
        _ensured = await Ensure(context, offline: true);
        _indexCount = await Catalog(context, IndexCount);
        _options = await Catalog(context, SessionOptions);

        if (!_ensured || _indexCount is not ["1"])
        {
            return;
        }

        await InsertAsAnOlderKernel(context.TableName);
        _olderWriterMatches = await context.Events.WhereCorrelation(context, _older.ToString()).CountAsync();
        _olderWriterRows = await context.Events.CountAsync();
    }

    [Fact] void should_have_ensured_the_index_before_the_older_writer_runs() => (_ensured, string.Concat(_indexCount)).ShouldEqual((true, "1"));
    [Fact] void should_write_on_a_session_that_meets_the_computed_column_requirements() => Assert.Equal(["111110"], _options);
    [Fact] void should_keep_accepting_the_insert_an_older_kernel_issues() => _olderWriterRows.ShouldEqual(2);
    [Fact] void should_find_what_the_older_kernel_wrote_by_correlation_id() => _olderWriterMatches.ShouldEqual(1);

    // An older kernel names only the columns it knows: every column that is not computed. It writes through a plain SqlClient session.
#pragma warning disable CA2100 // The names come from the catalog of the specification's own table.
    async Task InsertAsAnOlderKernel(string tableName)
    {
        await using var connection = new SqlConnection(_connectionString);
        await connection.OpenAsync();
        await using var read = connection.CreateCommand();
        read.CommandText = $"SELECT name FROM sys.columns WHERE object_id = OBJECT_ID('{tableName}') AND is_computed = 0 ORDER BY column_id";
        var columns = new List<string>();
        await using (var names = await read.ExecuteReaderAsync())
        {
            while (await names.ReadAsync())
            {
                columns.Add(names.GetString(0));
            }
        }

        // Copy the first row on the server so every column keeps its own type: a client-side DBNull parameter is typed
        // nvarchar, which SQL Server refuses to convert into a varbinary column.
        var source = columns.Select(_ => _ switch
        {
            "SequenceNumber" => "CAST(2 AS bigint)",
            "CorrelationId" => "@correlationId",
            _ => $"[{_}]"
        });
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"INSERT INTO [{tableName}] ({string.Join(", ", columns.Select(_ => $"[{_}]"))}) SELECT {string.Join(", ", source)} FROM [{tableName}] WHERE SequenceNumber = 1";
        insert.Parameters.AddWithValue("@correlationId", _older.ToString());

        await insert.ExecuteNonQueryAsync();
    }
#pragma warning restore CA2100
}
