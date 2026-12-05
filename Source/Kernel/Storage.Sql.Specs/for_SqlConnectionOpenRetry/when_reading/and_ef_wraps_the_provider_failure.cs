// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_reading;

public class and_ef_wraps_the_provider_failure : Specification
{
    [Theory]
    [InlineData(10054, 2)]
    [InlineData(18456, 1)]
    async Task should_classify_the_wrapped_provider_failure(int sqlServerNumber, int expectedAttempts)
    {
        // EF Core's non-retrying SQL Server strategy reports a transient provider failure this way.
        var failure = new InvalidOperationException("transient failure", a_sql_server_error.WithNumbers(sqlServerNumber));
        var time = new a_manual_time_provider();
        var attempts = 0;

        var read = SqlConnectionOpenRetry.Read(_ => ++attempts == 1 ? Task.FromException<int>(failure) : Task.FromResult(42), time);
        if (expectedAttempts > 1)
        {
            await time.WaitForTimers(2);
            time.Advance(TimeSpan.FromSeconds(1));
            (await read.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System)).ShouldEqual(42);
        }
        else
        {
            ReferenceEquals(await Catch.Exception(() => read), failure).ShouldBeTrue();
        }

        attempts.ShouldEqual(expectedAttempts);
    }
}
