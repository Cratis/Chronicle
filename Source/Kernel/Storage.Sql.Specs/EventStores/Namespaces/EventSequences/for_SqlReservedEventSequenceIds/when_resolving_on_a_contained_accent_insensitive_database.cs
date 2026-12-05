// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds;

/// <summary>
/// Resolves on a partially contained database, whose catalog collation differs from the database collation. Accent folding comes from the database leg, case folding from the catalog leg.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public class when_resolving_on_a_contained_accent_insensitive_database(SqlServerFixture fixture) : given.a_sql_server_resolution(fixture, "Latin1_General_100_CI_AI", true, false)
{
    [Theory]
    [InlineData("systém", "system")]
    [InlineData("SYSTEM", "system")]
    [InlineData("orders", null)]
    async Task should_resolve(string id, string? expected) => (await Resolve(id)).ShouldEqual(Expected(expected));
}
