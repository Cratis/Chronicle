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
    protected static readonly BranchScope _branchScope = BranchScope.ForBranch(Namespace, "Staging", "run-1");
    protected static readonly string _branch = _branchScope.ScopedNamespace.Value;
    protected string _mainFile;
    protected string _rehearsalFile;
    protected string _branchFile;
    protected IReadOnlyList<string> _mainTables;
    protected IReadOnlyList<string> _rehearsalTables;

    async Task Establish()
    {
        await using (var cluster = await _database.Cluster()) { }
        _mainFile = await Write(Namespace, 42);
        _rehearsalFile = await Write(_rehearsal, 7);
        _branchFile = await Write(_branch, 3);

        await _database.PrepareJobsStorage(Store, Namespace);
        await _database.PrepareJobsStorage(Store, _rehearsal);
        await _database.PrepareJobsStorage(Store, _branch);
        _mainTables = await Tables(_mainFile);
        _rehearsalTables = await Tables(_rehearsalFile);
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

    protected async Task<ulong> SequenceNumberIn(string @namespace)
    {
        await using var scope = await _database.Namespace(Store, @namespace);
        return (await scope.DbContext.EventSequences.SingleAsync()).SequenceNumber;
    }

    async Task<string> Write(string @namespace, ulong sequenceNumber)
    {
        await using var scope = await _database.Namespace(Store, @namespace);
        scope.DbContext.EventSequences.Add(new EventSequenceState { EventSequenceId = "event-log", SequenceNumber = sequenceNumber });
        await scope.DbContext.SaveChangesAsync();
        return new SqliteConnectionStringBuilder(scope.DbContext.Database.GetConnectionString()).DataSource;
    }
}
