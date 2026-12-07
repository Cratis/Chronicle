// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Sql.Connections;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_connections;

public class and_cluster_resolution_is_pending : given.a_database_for_target_resolution
{
    readonly TaskCompletionSource<ResolvedConnection> _pending = new(TaskCreationOptions.RunContinuationsAsynchronously);
    string?[] _schemas;

    void Establish() => _resolution.Resolve(ConnectionPurpose.Runtime, StorageConnectionKind.Cluster).Returns(_pending.Task);

    async Task Because()
    {
        // Keep the outer tasks so the calls must return without waiting for the resolver to finish.
        var first = Task.Factory.StartNew(_clusterTarget, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
        var second = Task.Factory.StartNew(_clusterTarget, CancellationToken.None, TaskCreationOptions.None, TaskScheduler.Default);
        var deadline = TimeSpan.FromSeconds(10);
        Task<SqlTarget>[] callers;
        try
        {
            callers = await Task.WhenAll(first, second).WaitAsync(deadline);
        }
        finally
        {
            _pending.SetResult(_resolved);
        }

        var targets = await Task.WhenAll(callers).WaitAsync(deadline);
        _schemas = targets.Select(target => new NpgsqlConnectionStringBuilder(target.ConnectionString).SearchPath).ToArray();
    }

    [Fact] void should_share_one_resolution() => _resolution.Received(1).Resolve(ConnectionPurpose.Runtime, StorageConnectionKind.Cluster);
    [Fact] void should_apply_the_resolved_schema_to_both_targets() => _schemas.ShouldEqual([_resolved.Schema, _resolved.Schema]);
}
