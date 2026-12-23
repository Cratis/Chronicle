// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_migrating_sqlite;

public class with_a_synchronous_caller : a_cluster_database
{
    string[] _pending;
    string? _remainingTimestamp;

    async Task Because()
    {
        MigrateSynchronously();

        _pending = await PendingClusterMigrations();
        using var deadline = new CancellationTokenSource(Deadline);
        _remainingTimestamp = await ReadLockTimestamp(deadline.Token);
    }

    void MigrateSynchronously()
    {
        var target = new SqlTarget(_connectionString, string.Empty, null);
        using var context = new ClusterDbContext(_database.BuildOptions<ClusterDbContext>(target));
        context.Database.Migrate();
    }

    [Fact] void should_apply_the_migrations() => _pending.ShouldBeEmpty();
    [Fact] void should_release_its_lock() => _remainingTimestamp.ShouldBeNull();
}
