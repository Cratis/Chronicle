// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_with_a_claim;

/// <summary>
/// Exercises durable claims through SqlSinkHarness.
/// </summary>
public class when_storing_claims_on_sqlite : when_claims_and_rows_are_written_together<SqlSinkHarness>
{
    /// <inheritdoc/>
    protected override SqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Interceptors = [capture] };
}
