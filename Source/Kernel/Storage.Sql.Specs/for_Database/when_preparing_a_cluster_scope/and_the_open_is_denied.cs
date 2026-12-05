// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Microsoft.Data.SqlClient;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_preparing_a_cluster_scope;

public class and_the_open_is_denied : Specification
{
    readonly a_manual_time_provider _time = new();
    readonly SqlException _failure = a_sql_server_error.WithNumbers(18456);
    an_open_interceptor _interceptor;
    Exception? _error;
    bool _reserved;

    void Establish() => _interceptor = new(_ => throw _failure);

    async Task Because()
    {
        _error = await Catch.Exception(() => _interceptor.WithContext((context, token) =>
            Database.PrepareClusterScope(context, openBudget: SqlConnectionOpenRetry.Budget, Reserve, _time, token)));
        while (_error is not null and not SqlException)
        {
            _error = _error.InnerException;
        }
    }

    [Fact] void should_surface_the_provider_failure() => _error.ShouldEqual(_failure);
    [Fact] void should_not_retry_the_open() => _interceptor.Attempts.ShouldEqual(1);
    [Fact] void should_not_reserve_the_database_name() => _reserved.ShouldBeFalse();

    Task Reserve(CancellationToken cancellationToken)
    {
        _reserved = true;
        return Task.CompletedTask;
    }
}
