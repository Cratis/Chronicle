// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_working_in_a_rehearsal.given;

public class a_rehearsal_on_sqlite : for_Database.given.a_sqlite_database
{
    protected const string Store = "orders";
    protected const string Namespace = "tenant";
    protected static readonly string _rehearsal = BranchScope.ForRehearsal(Namespace, "Staging").ScopedNamespace.Value;
    protected string _mainFile;
    protected string _rehearsalFile;
    protected IReadOnlyList<string> _tables;

    async Task Establish()
    {
        await using (var cluster = await _database.Cluster()) { }
        await using (var main = await _database.Namespace(Store, Namespace))
        {
            _mainFile = new SqliteConnectionStringBuilder(main.DbContext.Database.GetConnectionString()).DataSource;
            main.DbContext.EventSequences.Add(new EventSequenceState { EventSequenceId = "event-log", SequenceNumber = 42 });
            await main.DbContext.SaveChangesAsync();
        }

        await using (var rehearsal = await _database.Namespace(Store, _rehearsal))
        {
            _rehearsalFile = new SqliteConnectionStringBuilder(rehearsal.DbContext.Database.GetConnectionString()).DataSource;
            rehearsal.DbContext.EventSequences.Add(new EventSequenceState { EventSequenceId = "event-log", SequenceNumber = 7 });
            await rehearsal.DbContext.SaveChangesAsync();
        }

        await _database.PrepareJobsStorage(Store, Namespace);
        await _database.PrepareJobsStorage(Store, _rehearsal);
        _tables = await Tables(_mainFile);
    }

    protected static async Task<IReadOnlyList<string>> Tables(string file)
    {
        await using var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = file, Pooling = false }.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT name FROM sqlite_master WHERE type = 'table'";
        var tables = new List<string>();
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            tables.Add(reader.GetString(0));
        }

        return tables;
    }
}
