// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class and_access_is_denied : Specification
{
    [Theory]
    [InlineData(18456, null, false)]
    [InlineData(229, null, false)]
    [InlineData(4060, null, false)]
    [InlineData(4060, null, true)]
    [InlineData(null, PostgresErrorCodes.InvalidPassword, false)]
    [InlineData(null, PostgresErrorCodes.InsufficientPrivilege, false)]
    async Task should_surface_the_failure_without_retrying(int? sqlServerNumber, string? postgresCode, bool includesTransientError)
    {
        Exception failure = sqlServerNumber is { } number
            ? a_sql_server_error.WithNumbers(includesTransientError ? [-2, number] : [number])
            : new PostgresException("denied", "ERROR", "ERROR", postgresCode!);
        var time = new a_manual_time_provider();
        var attempts = 0;

        var open = SqlConnectionOpenRetry.Open(Open, timeProvider: time);

        open.IsFaulted.ShouldBeTrue();
        var error = await Catch.Exception(() => open);
        ReferenceEquals(error, failure).ShouldBeTrue();
        attempts.ShouldEqual(1);

        Task Open(CancellationToken cancellationToken)
        {
            attempts++;
            return Task.FromException(failure);
        }
    }
}
