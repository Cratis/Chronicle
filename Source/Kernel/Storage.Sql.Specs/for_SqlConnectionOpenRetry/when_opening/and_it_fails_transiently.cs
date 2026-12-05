// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class and_it_fails_transiently : Specification
{
    [Theory]
    [InlineData(-2, false)]
    [InlineData(258, false)]
    [InlineData(10054, false)]
    [InlineData(40613, false)]
    [InlineData(null, false)]
    [InlineData(null, true)]
    async Task should_open_after_the_transient_failure(int? sqlServerNumber, bool isBareTimeout)
    {
        Exception failure = sqlServerNumber switch
        {
            { } number => a_sql_server_error.WithNumbers(number),
            _ when isBareTimeout => new TimeoutException(),
            _ => new PostgresException("not ready", "ERROR", "ERROR", PostgresErrorCodes.CannotConnectNow)
        };
        var time = new a_manual_time_provider();
        var attempts = 0;

        var open = SqlConnectionOpenRetry.Open(_ => ++attempts == 1 ? Task.FromException(failure) : Task.CompletedTask, timeProvider: time);
        await time.WaitForTimers(2);
        open.IsCompleted.ShouldBeFalse();
        time.Advance(TimeSpan.FromSeconds(1));
        await open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);

        attempts.ShouldEqual(2);
    }
}
