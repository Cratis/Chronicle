// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// Exercises durable claims through PostgreSqlSinkHarness.
/// </summary>
/// <param name="fixture">The shared database server.</param>
[Collection(PostgreSqlCollection.Name)]
public class when_storing_claims_on_postgresql(PostgreSqlFixture fixture) : when_silos_deliver_claimed_writes_at_the_same_time<PostgreSqlSinkHarness>
{
    /// <inheritdoc/>
    protected override PostgreSqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
