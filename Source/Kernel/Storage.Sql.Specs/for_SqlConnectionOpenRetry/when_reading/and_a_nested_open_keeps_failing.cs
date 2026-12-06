// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_reading;

public class and_a_nested_open_keeps_failing : Specification
{
    readonly a_manual_time_provider _time = new();
    readonly Exception _firstFailure = a_sql_server_error.WithNumbers(-2);
    readonly Exception _openFailure = a_sql_server_error.WithNumbers(-2);
    Exception? _error;
    int _attempts;

    async Task Because()
    {
        var read = SqlConnectionOpenRetry.Read(Read, _time);
        await _time.WaitForTimers(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await _time.WaitForTimers(4); // The nested open has started its own budget and backoff.
        _time.Advance(SqlConnectionOpenRetry.Budget - TimeSpan.FromSeconds(1));
        _error = await Catch.Exception(() => read.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));
    }

    [Fact] void should_surface_the_provider_failure_at_the_outer_deadline() => ReferenceEquals(_error, _firstFailure).ShouldBeTrue();

    async Task<int> Read(CancellationToken cancellationToken)
    {
        if (++_attempts == 1)
        {
            throw _firstFailure;
        }

        await SqlConnectionOpenRetry.Open(_ => Task.FromException(_openFailure), _time, cancellationToken);
        return 42;
    }
}
