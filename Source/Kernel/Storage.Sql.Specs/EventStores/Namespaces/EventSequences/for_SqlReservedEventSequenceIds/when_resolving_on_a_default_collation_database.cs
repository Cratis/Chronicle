// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_SqlReservedEventSequenceIds;

/// <summary>
/// Resolves on a database with the server default collation, which does not fold accents.
/// </summary>
/// <param name="fixture">The SQL Server fixture.</param>
[Collection(SqlServerCollection.Name)]
public class when_resolving_on_a_default_collation_database(SqlServerFixture fixture) : given.a_sql_server_resolution(fixture, null, false, false)
{
    [Theory]
    [InlineData("systém", null)]
    [InlineData("System", "system")]
    [InlineData("SYSTEM", "system")]
    [InlineData("orders", null)]
    async Task should_resolve(string id, string? expected) => (await Resolve(id)).ShouldEqual(Expected(expected));
}
