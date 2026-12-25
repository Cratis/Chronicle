// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_getting_the_last_handled_position;

public class and_the_table_lacks_the_column : Cratis.Chronicle.Storage.Sinks.for_ISink.given.an_accumulating_read_model<SqlSinkHarness>
{
    SqlSinkHarness _sql;
    LastHandledPosition _result;

    protected override SqlSinkHarness CreateHarness() => _sql = new();

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(1), 42UL);
        await using var connection = new SqliteConnection(_sql.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = $"ALTER TABLE \"{ContainerName}\" DROP COLUMN \"{WellKnownProperties.LastHandledEventSequenceNumber}\"";
        await command.ExecuteNonQueryAsync();

        // A table from an earlier release is met by a silo that has just started, so nothing is remembered about its shape.
        new ReadModelMigrator(
            new TableMigrator<ReadModelDbContext>(Substitute.For<ILogger<TableMigrator<ReadModelDbContext>>>()),
            Substitute.For<ILogger<ReadModelMigrator>>()).ClearMigrationCache(_sql.ConnectionString);
    }

    async Task Because() => _result = await _sink.GetLastHandledPosition(_key);

    [Fact] public void should_report_unknown() => _result.ShouldEqual(LastHandledPosition.Unknown);
}
