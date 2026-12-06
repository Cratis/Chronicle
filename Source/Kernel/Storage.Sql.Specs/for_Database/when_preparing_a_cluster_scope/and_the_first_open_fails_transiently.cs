// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_preparing_a_cluster_scope;

public class and_the_first_open_fails_transiently : Specification
{
    readonly a_manual_time_provider _time = new();
    readonly an_open_interceptor _interceptor = new(attempt =>
        attempt == 1 ? throw a_sql_server_error.WithNumbers(-2) : InterceptionResult.Suppress());
    int _reserveCalls;
    int _openAttemptsAtReservation;

    async Task Because()
    {
        var prepare = _interceptor.WithContext((context, token) => Database.PrepareClusterScope(context, openBudget: SqlConnectionOpenRetry.Budget, Reserve, _time, token));
        await _time.WaitForTimers(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await prepare.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
    }

    [Fact] void should_reserve_the_database_name_once() => _reserveCalls.ShouldEqual(1);
    [Fact] void should_reserve_the_database_name_after_the_successful_open() => _openAttemptsAtReservation.ShouldEqual(2);

    Task Reserve(CancellationToken cancellationToken)
    {
        _reserveCalls++;
        _openAttemptsAtReservation = _interceptor.Attempts;
        return Task.CompletedTask;
    }
}
