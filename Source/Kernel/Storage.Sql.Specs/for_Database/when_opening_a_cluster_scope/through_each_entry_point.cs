// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_Database.given;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_opening_a_cluster_scope;

public class through_each_entry_point : Specification
{
    a_recording_database _database;
    CancellationToken _callerToken;

    async Task Because()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        using var cancellation = new CancellationTokenSource();
        _callerToken = cancellation.Token;
        _database = new(services);

        await Catch.Exception(_database.Cluster);
        await Catch.Exception(() => _database.Cluster(_callerToken));
        await Catch.Exception(_database.ClusterForMembership);
        await Catch.Exception(() => _database.ClusterForRetriedRead(_callerToken));
    }

    [Fact] void should_use_the_request_budget_without_a_token_for_the_public_scope() =>
        _database.Opens[0].ShouldEqual(((TimeSpan?)SqlConnectionOpenRetry.RequestBudget, CancellationToken.None));

    [Fact] void should_use_the_startup_budget_and_caller_token_for_the_startup_scope() =>
        _database.Opens[1].ShouldEqual(((TimeSpan?)SqlConnectionOpenRetry.Budget, _callerToken));

    [Fact] void should_not_pre_open_the_membership_scope() =>
        _database.Opens[2].ShouldEqual((null, CancellationToken.None));

    [Fact] void should_not_pre_open_the_retried_read_scope_but_still_pass_the_caller_token() =>
        _database.Opens[3].ShouldEqual((null, _callerToken));
}
