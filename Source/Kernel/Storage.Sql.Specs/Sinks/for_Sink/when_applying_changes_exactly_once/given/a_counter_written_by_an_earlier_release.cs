// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.Data.Sqlite;
using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.given;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once.given;

/// <summary>
/// A counter whose positions can be put back in the format of releases that kept one position for each read model and partition.
/// </summary>
public abstract class a_counter_written_by_an_earlier_release : Contract.a_counter_written_by_several_partitions<SqlSinkHarness>
{
    SqlSinkHarness _sqlHarness;

    protected override SqlSinkHarness CreateHarness() => _sqlHarness = new();

    /// <summary>
    /// Replaces the positions of every destination with the single one the earlier release would have kept for the partition.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    protected async Task StorePositionsAsTheEarlierRelease()
    {
        await using var connection = await Open();
        var positions = new List<(string ReadModelKey, string ReadModel, string Partition, long SequenceNumber)>();
        await using (var select = connection.CreateCommand())
        {
            select.CommandText = $"SELECT ReadModelKey, ReadModel, Partition, MAX(EventSequenceNumber) FROM \"{WellKnownTableNames.SinkAppliedPositions}\" GROUP BY ReadModelKey, ReadModel, Partition";
            await using var reader = await select.ExecuteReaderAsync();
            while (await reader.ReadAsync())
            {
                positions.Add((reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetInt64(3)));
            }
        }

        await using (var delete = connection.CreateCommand())
        {
            delete.CommandText = $"DELETE FROM \"{WellKnownTableNames.SinkAppliedPositions}\"";
            await delete.ExecuteNonQueryAsync();
        }

        foreach (var (readModelKey, readModel, partition, sequenceNumber) in positions)
        {
            await using var insert = connection.CreateCommand();
            insert.CommandText = $"INSERT INTO \"{WellKnownTableNames.SinkAppliedPositions}\" (ReadModelKey, PartitionKey, ReadModel, Partition, EventSequenceNumber) VALUES ($readModelKey, $partitionKey, $readModel, $partition, $sequenceNumber)";
            insert.Parameters.AddWithValue("$readModelKey", readModelKey);
            insert.Parameters.AddWithValue("$partitionKey", SinkAppliedPosition.Digest(partition));
            insert.Parameters.AddWithValue("$readModel", readModel);
            insert.Parameters.AddWithValue("$partition", partition);
            insert.Parameters.AddWithValue("$sequenceNumber", sequenceNumber);
            await insert.ExecuteNonQueryAsync();
        }
    }

    protected async Task<long> CountPositionsOfTheEarlierRelease()
    {
        await using var connection = await Open();
        await using var command = connection.CreateCommand();
        command.CommandText = $"SELECT COUNT(*) FROM \"{WellKnownTableNames.SinkAppliedPositions}\" WHERE PartitionKey NOT LIKE '{SinkAppliedPosition.DestinationMarker}%'";
        return (long)(await command.ExecuteScalarAsync())!;
    }

    async Task<SqliteConnection> Open()
    {
        var connection = new SqliteConnection(_sqlHarness.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }
}
