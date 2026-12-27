// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_time_zone_is_set_for_the_connection_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    [Theory]
    [InlineData(";Timezone=Europe/Oslo", false)]
    [InlineData("", true)]
    public async Task should_use_the_zone_of_the_session(string connectionOptions, bool withSetStatement)
    {
        await Arrange(null, connectionOptions, interceptors: withSetStatement ? [new SetTimeZone()] : []);

        await CreateLegacyTable();
        await Apply(At(Summer), 1, Set("count", 1));
        await Apply(At(Summer), 2, Set("count", 2));
        var error = await Catch.Exception(() => Apply(At(Repeated), 3, Set("count", 3)));

        error.ShouldBeOfExactType<DateTimeKeyInRepeatedHour>();
        (await Stored()).ShouldEqual("2:0");
    }

    class SetTimeZone : DbConnectionInterceptor
    {
        const string Statement = "SET timezone = 'Europe/Oslo'";

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData)
        {
            using var command = connection.CreateCommand();
            command.CommandText = Statement;
            command.ExecuteNonQuery();
        }

        public override async Task ConnectionOpenedAsync(DbConnection connection, ConnectionEndEventData eventData, CancellationToken cancellationToken = default)
        {
            await using var command = connection.CreateCommand();
            command.CommandText = Statement;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }
}
