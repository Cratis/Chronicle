// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key.given;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(PostgreSqlCollection.Name)]
public class and_the_connection_is_opened_on_postgresql(PostgreSqlFixture fixture) : a_postgresql_sink_with_time_keys(fixture)
{
    readonly BlockingOpens _opens = new();

    async Task Because()
    {
        await Arrange("Europe/Oslo", interceptors: [_opens]);
        await Apply(At(Summer), 1, Set("joinId", "G"));
        await Apply(At(Summer), 2, Join("count", 5));
        await _sink.FindOrDefault(KeyFor(At(Summer)));
    }

    [Fact]
    public void should_not_block_on_opening_it() => _opens.Count.ShouldEqual(0);

    class BlockingOpens : DbConnectionInterceptor
    {
        public int Count { get; private set; }

        public override void ConnectionOpened(DbConnection connection, ConnectionEndEventData eventData) => Count++;
    }
}
