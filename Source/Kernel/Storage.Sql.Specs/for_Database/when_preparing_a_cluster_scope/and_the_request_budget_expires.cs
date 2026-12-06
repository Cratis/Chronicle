// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.Data.SqlClient;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_preparing_a_cluster_scope;

public class and_the_request_budget_expires : Specification
{
    readonly a_manual_time_provider _time = new();
    an_open_interceptor _interceptor;
    SqlException? _lastFailure;
    Exception? _error;
    bool _retryingBeforeTheBudget;
    bool _reserved;

    void Establish() => _interceptor = new(_ =>
    {
        _lastFailure = a_sql_server_error.WithNumbers(-2);
        throw _lastFailure;
    });

    async Task Because()
    {
        var prepare = _interceptor.WithContext((context, token) =>
            Database.PrepareClusterScope(context, SqlConnectionOpenRetry.RequestBudget, Reserve, _time, token));
        await _time.WaitForTimers(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await _time.WaitForTimers(3);
        _time.Advance(TimeSpan.FromSeconds(2));
        await _time.WaitForTimers(4);
        _time.Advance(TimeSpan.FromSeconds(4));
        await _time.WaitForTimers(5);
        _time.Advance(TimeSpan.FromMilliseconds(7900));
        _retryingBeforeTheBudget = !prepare.IsCompleted;
        _time.Advance(TimeSpan.FromMilliseconds(100));
        _error = await Catch.Exception(() => prepare.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System));
        while (_error is not null and not SqlException)
        {
            _error = _error.InnerException;
        }
    }

    [Fact] void should_still_be_retrying_just_before_fifteen_seconds() => _retryingBeforeTheBudget.ShouldBeTrue();
    [Fact] void should_surface_the_last_provider_failure() => ReferenceEquals(_error, _lastFailure).ShouldBeTrue();
    [Fact] void should_not_start_another_attempt_after_the_deadline() => _interceptor.Attempts.ShouldEqual(4);
    [Fact] void should_not_reserve_the_database_name() => _reserved.ShouldBeFalse();

    Task Reserve(CancellationToken cancellationToken)
    {
        _reserved = true;
        return Task.CompletedTask;
    }
}
