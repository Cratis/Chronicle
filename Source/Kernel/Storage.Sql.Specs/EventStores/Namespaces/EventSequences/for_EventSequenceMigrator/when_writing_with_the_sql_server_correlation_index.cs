// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

[Collection(SqlServerCollection.Name)]
public class when_writing_with_the_sql_server_correlation_index(SqlServerFixture fixture) : given.a_sql_server_correlation_sequence(fixture)
{
    const string SessionOptions = "SELECT CONCAT(SESSIONPROPERTY('ANSI_NULLS'), SESSIONPROPERTY('ANSI_PADDING'), SESSIONPROPERTY('ANSI_WARNINGS'), SESSIONPROPERTY('ARITHABORT')," +
        " SESSIONPROPERTY('CONCAT_NULL_YIELDS_NULL'), SESSIONPROPERTY('QUOTED_IDENTIFIER'), SESSIONPROPERTY('NUMERIC_ROUNDABORT')) AS Value";

    readonly CorrelationId _older = CorrelationId.New();
    string[] _options = [];
    int _olderWriterMatches;
    int _olderWriterRows;

    async Task Because()
    {
        await Append(1, CorrelationId.New());
        await using var context = _host!.CreateContext();
        await Ensure(context, offline: true);
        _options = await Catalog(context, SessionOptions);

        await InsertAsAnOlderKernel(context.TableName);
        _olderWriterMatches = await context.Events.WhereCorrelation(context, _older.ToString()).CountAsync();
        _olderWriterRows = await context.Events.CountAsync();
    }

    [Fact] void should_write_on_a_session_that_meets_the_computed_column_requirements() => Assert.Equal(["1111110"], _options);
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

        read.CommandText = $"SELECT {string.Join(", ", columns.Select(_ => $"[{_}]"))} FROM [{tableName}] WHERE SequenceNumber = 1";
        var values = new object[columns.Count];
        await using (var row = await read.ExecuteReaderAsync())
        {
            await row.ReadAsync();
            row.GetValues(values);
        }

        values[columns.IndexOf("SequenceNumber")] = 2L;
        values[columns.IndexOf("CorrelationId")] = _older.ToString();
        await using var insert = connection.CreateCommand();
        insert.CommandText = $"INSERT INTO [{tableName}] ({string.Join(", ", columns.Select(_ => $"[{_}]"))}) VALUES ({string.Join(", ", columns.Select((_, index) => $"@p{index}"))})";
        for (var index = 0; index < columns.Count; index++)
        {
            insert.Parameters.AddWithValue($"@p{index}", values[index]);
        }

        await insert.ExecuteNonQueryAsync();
    }
#pragma warning restore CA2100
}
