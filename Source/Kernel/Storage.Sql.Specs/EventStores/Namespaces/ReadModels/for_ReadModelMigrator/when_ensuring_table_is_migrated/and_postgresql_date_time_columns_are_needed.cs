// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels.for_ReadModelMigrator.when_ensuring_table_is_migrated;

[Collection(PostgreSqlCollection.Name)]
public class and_postgresql_date_time_columns_are_needed(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Theory]
    [InlineData(false, false, "timestamp without time zone:timestamp without time zone")]
    [InlineData(false, true, "timestamp with time zone:timestamp with time zone")]
    [InlineData(true, false, "timestamp without time zone:timestamp without time zone")]
    [InlineData(true, true, "timestamp without time zone:timestamp with time zone")]
    public async Task should_use_the_cluster_capability_without_changing_existing_columns(bool existingTable, bool reached, string expectedTypes)
    {
        var release = reached ? ClusterReleaseBoundary.PostgreSqlDateTimeKeys : new SemanticVersion(19, 276, 5);
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(release, 1)], Unpublished: 0, Omitted: 0));
        DateTimeColumnGate = new PostgreSqlDateTimeColumnFloor(() => releases);
        await Arrange("UTC");
        if (existingTable)
        {
            await CreateLegacyTable();
            await Execute("ALTER TABLE time_keys DROP COLUMN at");
        }

        await Apply(At(Winter), 1, Set("at", At(Summer)));

        await using var connection = new NpgsqlConnection(_harness.ConnectionString);
        await connection.OpenAsync();
        await using var command = connection.CreateCommand();
        command.CommandText = "SELECT concat_ws(':', pg_typeof(id), pg_typeof(at)) FROM time_keys";
        var actualTypes = await command.ExecuteScalarAsync();
        actualTypes.ShouldEqual(expectedTypes);
    }
}
