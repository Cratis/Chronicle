// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.SingleWriter;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Cluster.Patching;
using Cratis.Chronicle.Storage.Sql.Cluster.Security;
using Cratis.Chronicle.Storage.Sql.Connections;
using Cratis.Chronicle.Storage.Sql.for_Database.given;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_opening_a_cluster_scope;

public class from_storage_callers : Specification
{
    a_recording_database _database;
    CancellationToken _acquireToken;
    CancellationToken _renewToken;
    CancellationToken _releaseToken;

    async Task Because()
    {
        await using var services = new ServiceCollection().BuildServiceProvider();
        using var acquiring = new CancellationTokenSource();
        using var renewing = new CancellationTokenSource();
        using var releasing = new CancellationTokenSource();
        _acquireToken = acquiring.Token;
        _renewToken = renewing.Token;
        _releaseToken = releasing.Token;
        _database = new(services);

        var claim = new SingleWriterLeaseClaim(new("Owner-A"), TimeSpan.FromSeconds(30), "cluster", "service", "host", "1.0");
        var lease = new SqlSingleWriterLeaseStorage(_database);
        await Catch.Exception(() => lease.TryAcquire(claim, _acquireToken));
        await Catch.Exception(() => lease.Renew(claim.Owner, claim.Ttl, _renewToken));
        await Catch.Exception(() => lease.Release(claim.Owner, _releaseToken));

        var reminders = new ReminderTable(_database);
        var system = new SystemStorage(_database);
        var patches = new PatchStorage(_database);
        using var cluster = new ClusterStorage(
            _database,
            Substitute.For<IInstancesOf<ISinkFactory>>(),
            Substitute.For<Choreography.Storage.IJobsStorage>(),
            JsonSerializerOptions.Default,
            Substitute.For<Json.IExpandoObjectConverter>());
        using var users = new UserStorage(_database);
        await Catch.Exception(() => reminders.ReadRows(GrainId.Create("t", "k"), CancellationToken.None));
        await Catch.Exception(system.GetPatchingKernelVersion);
        await Catch.Exception(patches.GetAll);
        await Catch.Exception(cluster.GetEventStores);
        await Catch.Exception(users.GetAll);
    }

    [Fact] void should_use_the_startup_budget_and_acquire_token_for_acquisition() =>
        _database.Opens[0].ShouldEqual(((TimeSpan?)SqlConnectionOpenRetry.Budget, _acquireToken));

    [Fact] void should_use_the_startup_budget_and_renew_token_for_renewal() =>
        _database.Opens[1].ShouldEqual(((TimeSpan?)SqlConnectionOpenRetry.Budget, _renewToken));

    [Fact] void should_use_the_startup_budget_and_release_token_for_release() =>
        _database.Opens[2].ShouldEqual(((TimeSpan?)SqlConnectionOpenRetry.Budget, _releaseToken));

    [Fact] void should_not_pre_open_for_a_reminder_read() => _database.Opens[3].Budget.ShouldBeNull();

    [Fact] void should_keep_the_startup_budget_for_system_patch_and_cluster_storage() =>
        _database.Opens.Skip(4).Take(3).Select(open => open.Budget).ShouldEqual(
            [SqlConnectionOpenRetry.Budget, SqlConnectionOpenRetry.Budget, SqlConnectionOpenRetry.Budget]);

    [Fact] void should_use_the_request_budget_for_user_storage() =>
        _database.Opens[7].ShouldEqual(((TimeSpan?)SqlConnectionOpenRetry.RequestBudget, CancellationToken.None));
}
