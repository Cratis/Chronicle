// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// Main and parent writes from one delivery must be independent.
/// </summary>
/// <param name="fixture">The shared database server.</param>
[Collection(SqlServerCollection.Name)]
public class and_the_event_also_writes_the_parent_on_sql_server(SqlServerFixture fixture) : ClaimSpecs.and_the_event_also_writes_the_parent<SqlServerSinkHarness>
{
    /// <inheritdoc/>
    protected override SqlServerSinkHarness CreateHarness() => new() { Fixture = fixture };
}
