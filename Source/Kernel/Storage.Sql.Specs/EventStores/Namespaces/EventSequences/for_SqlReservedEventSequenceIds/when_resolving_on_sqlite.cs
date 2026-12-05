// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Data.Common;
using Microsoft.Data.Sqlite;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds;

/// <summary>
/// Resolves on SQLite, whose names fold case but not accents.
/// </summary>
public class when_resolving_on_sqlite : given.a_resolution
{
    protected override string Dialect => "sqlite";

    protected override async Task<DbConnection> OpenConnection()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        return connection;
    }

    [Theory]
    [InlineData("SYSTEM", "system")]
    [InlineData("systém", null)]
    [InlineData("orders", null)]
    [InlineData("INBOX-store", "inbox")]
    [InlineData("inbox-store", "inbox")]
    [InlineData("INBOX-unregistered", "inbox")]
    [InlineData("inbox-unregistered", null)]
    async Task should_resolve(string id, string? expected) => (await Resolve(id)).ShouldEqual(Expected(expected));
}
