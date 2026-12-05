// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_reading;

public class and_ef_wraps_the_provider_failure : Specification
{
    [Theory]
    [InlineData(10054, false, 2)]
    [InlineData(18456, false, 1)]
    [InlineData(10054, true, 2)]
    [InlineData(18456, true, 1)]
    async Task should_classify_the_wrapped_provider_failure(int sqlServerNumber, bool retryingStrategy, int expectedAttempts)
    {
        // EF Core's non-retrying SQL Server strategy wraps a transient provider failure in InvalidOperationException;
        // a retrying strategy that ran out of attempts wraps the last failure in RetryLimitExceededException.
        var providerFailure = a_sql_server_error.WithNumbers(sqlServerNumber);
        Exception failure = retryingStrategy
            ? new RetryLimitExceededException("retry limit exceeded", providerFailure)
            : new InvalidOperationException("transient failure", providerFailure);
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
