// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections.for_ClusterContextOpen.given;
using Cratis.Chronicle.Storage.Sql.for_LiveQuery.given;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_preparing_a_cluster_scope;

public class and_it_is_for_membership : Specification
{
    readonly a_manual_time_provider _time = new();
    readonly an_open_interceptor _interceptor = new(_ => throw a_sql_server_error.WithNumbers(-2));
    bool _reserved;

    Task Because() => _interceptor.WithContext((context, token) =>
        Database.PrepareClusterScope(context, retryOpen: false, Reserve, _time, token));

    [Fact] void should_reserve_the_database_name() => _reserved.ShouldBeTrue();
    [Fact] void should_not_pre_open_the_connection() => _interceptor.Attempts.ShouldEqual(0);

    Task Reserve(CancellationToken cancellationToken)
    {
        _reserved = true;
        return Task.CompletedTask;
    }
}
