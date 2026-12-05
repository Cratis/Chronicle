// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.when_opening;

public class and_the_budget_expires : Specification
{
    readonly a_manual_time_provider _time = new();
    readonly Exception _firstFailure = a_sql_server_error.WithNumbers(-2);
    readonly Exception _lastFailure = a_sql_server_error.WithNumbers(258);
    readonly TaskCompletionSource _lastAttemptStarted = new(TaskCreationOptions.RunContinuationsAsynchronously);
    Exception? _error;
    int _attempts;

    async Task Because()
    {
        var open = SqlConnectionOpenRetry.Open(Open, timeProvider: _time);
        await _time.WaitForTimers(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await _time.WaitForTimers(3);
        _time.Advance(TimeSpan.FromSeconds(2));
        await _lastAttemptStarted.Task.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
        _time.Advance(SqlConnectionOpenRetry.Budget - TimeSpan.FromSeconds(3));
        _error = await Catch.Exception(() => open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));
    }

    [Fact] void should_surface_the_most_recent_provider_failure() => ReferenceEquals(_error, _lastFailure).ShouldBeTrue();
    [Fact] void should_not_start_another_attempt() => _attempts.ShouldEqual(3);
    [Fact] void should_back_off_exponentially_between_attempts() => _time.RequestedDelays.Skip(1).ShouldEqual([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(2)]);

    Task Open(CancellationToken cancellationToken)
    {
        switch (++_attempts)
        {
            case 1: return Task.FromException(_firstFailure);
            case 2: return Task.FromException(_lastFailure);
            default:
                _lastAttemptStarted.SetResult();
                return an_open_that_never_completes.Until(cancellationToken);
        }
    }
}
