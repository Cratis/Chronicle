// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ClaimSpecs = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_with_a_claim;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// The claim and its release must be invisible to readers and watchers.
/// </summary>
/// <param name="fixture">The shared database server.</param>
[Collection(PostgreSqlCollection.Name)]
public class and_the_row_is_read_and_watched_on_postgresql(PostgreSqlFixture fixture) : ClaimSpecs.and_the_row_is_read_and_watched<PostgreSqlSinkHarness>
{
    /// <inheritdoc/>
    protected override PostgreSqlSinkHarness CreateHarness() => new() { Fixture = fixture };
}
