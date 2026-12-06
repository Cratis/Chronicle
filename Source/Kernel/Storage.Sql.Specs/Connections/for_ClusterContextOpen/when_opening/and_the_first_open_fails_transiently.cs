// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.when_opening;

public class and_the_first_open_fails_transiently : Specification
{
    readonly a_manual_time_provider _time = new();
    readonly an_open_interceptor _interceptor = new(attempt =>
        attempt == 1 ? throw a_sql_server_error.WithNumbers(-2) : InterceptionResult.Suppress());

    async Task Because()
    {
        var open = _interceptor.WithContext((context, token) => ClusterContextOpen.Open(context, SqlConnectionOpenRetry.Budget, _time, token));
        await _time.WaitForTimers(2);
        _time.Advance(TimeSpan.FromSeconds(1));
        await open.WaitAsync(TimeSpan.FromSeconds(15), TimeProvider.System);
    }

    [Fact] void should_open_successfully_on_the_second_attempt() => _interceptor.Attempts.ShouldEqual(2);
}
