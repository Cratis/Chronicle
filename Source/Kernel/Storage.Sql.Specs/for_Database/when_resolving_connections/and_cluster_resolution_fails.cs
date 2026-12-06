// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Configuration;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.for_Database.when_resolving_connections;

public class and_cluster_resolution_fails : given.a_database_for_target_resolution
{
    readonly InvalidOperationException _failure = new();
    Exception? _firstFailure;
    string? _schema;

    void Establish() => _resolution.Resolve(ConnectionPurpose.Runtime, StorageConnectionKind.Cluster)
        .Returns(Task.FromException<ResolvedConnection>(_failure), Task.FromResult(_resolved));

    async Task Because()
    {
        _firstFailure = await Catch.Exception(_clusterTarget);
        var target = await _clusterTarget();
        _schema = new NpgsqlConnectionStringBuilder(target.ConnectionString).SearchPath;
    }

    [Fact] void should_surface_the_resolution_failure() => _firstFailure.ShouldEqual(_failure);
    [Fact] void should_use_the_fresh_resolution_on_the_next_call() => _schema.ShouldEqual(_resolved.Schema);
}
