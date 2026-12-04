// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds;

/// <summary>
/// Resolves on PostgreSQL, whose identifiers are compared case sensitively.
/// </summary>
/// <param name="fixture">The PostgreSQL fixture.</param>
[Collection(PostgreSqlCollection.Name)]
public class when_resolving_on_postgresql(PostgreSqlFixture fixture) : given.a_resolution
{
    protected override ReservedDestinationProvider Provider => ReservedDestinationProvider.PostgreSql;

    protected override async Task<System.Data.Common.DbConnection> OpenConnection()
    {
        var connection = new NpgsqlConnection(fixture.ConnectionString);
        await connection.OpenAsync();
        return connection;
    }

    [Theory]
    [InlineData("System", null)]
    [InlineData("system", "system")]
    [InlineData("orders", null)]
    [InlineData("Inbox-store", null)]
    [InlineData("inbox-store", null)]
    async Task should_resolve(string id, string? expected) => (await Resolve(id)).ShouldEqual(Expected(expected));
}
