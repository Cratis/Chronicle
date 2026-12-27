// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// Exercises durable claims through SqlServerSinkHarness.
/// </summary>
/// <param name="fixture">The shared database server.</param>
[Collection(SqlServerCollection.Name)]
public class when_storing_claims_on_sql_server(SqlServerFixture fixture) : when_silos_deliver_claimed_writes_at_the_same_time<SqlServerSinkHarness>
{
    /// <inheritdoc/>
    protected override SqlServerSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
