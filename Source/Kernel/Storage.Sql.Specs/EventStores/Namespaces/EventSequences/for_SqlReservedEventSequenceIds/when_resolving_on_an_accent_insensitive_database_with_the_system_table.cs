// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds;

/// <summary>
/// Resolves on a database that is accent insensitive, once the system table exists.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public class when_resolving_on_an_accent_insensitive_database_with_the_system_table(SqlServerFixture fixture) : given.a_sql_server_resolution(fixture, "Latin1_General_100_CI_AI", false, true)
{
    [Theory]
    [InlineData("systém", "system")]
    [InlineData("SYSTEM", "system")]
    [InlineData("System\u00AD", "system")]
    [InlineData("Event-Lóg", "log")]
    [InlineData("ínbox-store", "inbox")]
    [InlineData("INBOX-stóre", "inbox")]
    [InlineData("INBOX-unregistered", "inbox")]
    [InlineData("ÍNBOX-unregistered", "inbox")]
    [InlineData("inbox-unregistered", null)]
    [InlineData("orders", null)]
    async Task should_resolve(string id, string? expected) => (await Resolve(id)).ShouldEqual(Expected(expected));
}
