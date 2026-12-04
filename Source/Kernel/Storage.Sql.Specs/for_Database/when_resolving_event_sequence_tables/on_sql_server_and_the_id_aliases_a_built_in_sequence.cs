// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_event_sequence_tables;

[Collection(SqlServerCollection.Name)]
public class on_sql_server_and_the_id_aliases_a_built_in_sequence(SqlServerFixture fixture) : given.a_sql_server_database(fixture)
{
    string _connection;
    string _before;
    string _after;
    Exception[] _errors;
    Exception _exact;

    async Task Establish()
    {
        await using var ns = await Database.Namespace(Store, Namespace);
        _connection = ns.DbContext.Database.GetConnectionString()!;
        _before = await TableNames(_connection);
    }

    static async Task<string> TableNames(string connectionString)
    {
        await using var connection = new Microsoft.Data.SqlClient.SqlConnection(connectionString);
        await connection.OpenAsync();
        await using var command = new Microsoft.Data.SqlClient.SqlCommand("SELECT COUNT(*), COALESCE(CAST(CHECKSUM_AGG(CHECKSUM(name)) AS nvarchar(40)), N'') FROM sys.tables", connection);
        await using var reader = await command.ExecuteReaderAsync();
        await reader.ReadAsync();
        return $"{reader.GetInt32(0)}|{reader.GetString(1)}";
    }

    async Task Because()
    {
        _errors = new Exception[3];
        string[] ids = ["SYSTEM", "Event-Log", $"INBOX-{Store.ToUpperInvariant()}"];
        for (var i = 0; i < ids.Length; i++)
        {
            _errors[i] = await Catch.Exception(async () =>
            {
                await using var table = await Database.EventSequenceTable(Store, Namespace, ids[i]);
            });
        }

        _after = await TableNames(_connection);
        _exact = await Catch.Exception(async () =>
        {
            await using var table = await Database.EventSequenceTable(Store, Namespace, $"inbox-{Store}");
        });
    }

    [Fact] void should_refuse_every_alias() => _errors.ShouldEachConformTo(error => error is ReservedEventSequenceName);
    [Fact] void should_not_create_or_migrate_any_table() => _after.ShouldEqual(_before);
    [Fact] void should_still_open_the_exact_canonical_inbox() => _exact.ShouldBeNull();
}
