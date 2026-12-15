// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Storage.Sql.Cluster;
using Cratis.Chronicle.Storage.Sql.Connections;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql;

/// <content>The part of <see cref="Database"/> that records proof of namespace database creation.</content>
public partial class Database
{
    static async Task<NamespaceDatabaseCreation?> FindCreation(ClusterDbContext cluster, DatabaseIdentity identity, CancellationToken cancellationToken = default)
    {
        var creation = await cluster.NamespaceDatabaseCreations.FindAsync([identity.EventStore, identity.BindingNamespace], cancellationToken);
        return creation?.EventStore == identity.EventStore && creation.Namespace == identity.BindingNamespace ? creation : null;
    }

    static bool IsMissingSqliteProof(Exception error) => error is SqliteException { SqliteErrorCode: 1 } sqlite &&
        sqlite.Message.Contains("no such table:", StringComparison.Ordinal);

    async Task RecordNamespaceCreation(DatabaseIdentity identity, string physicalName, CancellationToken cancellationToken)
    {
        var target = await ClusterTargetAsync(ConnectionPurpose.Schema);
        await using var cluster = new ClusterDbContext(BuildOptions<ClusterDbContext>(target));
        await MigrateWithLock(cluster, target, $"cluster:{target.ConnectionString}", cancellationToken);
        var creation = await FindCreation(cluster, identity, cancellationToken);
        if (creation is null)
        {
            creation = new() { EventStore = identity.EventStore, Namespace = identity.BindingNamespace };
            cluster.NamespaceDatabaseCreations.Add(creation);
        }

        creation.PhysicalName = physicalName;
        creation.CreationId = Guid.NewGuid();
        await cluster.SaveChangesAsync(cancellationToken);
    }

    async Task<Guid?> NamespaceCreationProof(DatabaseIdentity identity, string physicalName)
    {
        var target = WithoutCreate(await ClusterTargetAsync(ConnectionPurpose.Schema));
        await using var cluster = new ClusterDbContext(BuildOptions<ClusterDbContext>(target));
        try
        {
            var creation = await FindCreation(cluster, identity);
            return creation?.PhysicalName == physicalName ? creation.CreationId : null;
        }
        catch (Exception error) when (IsMissingStorage(error) || IsMissingSqliteProof(error))
        {
            // A cluster that has not yet migrated has no proof.
            return null;
        }
    }

    async Task ClearNamespaceCreationProof(DatabaseIdentity identity, Guid creationId, Func<Task<bool>> stillRemoving)
    {
        await using var cluster = await OpenUnmigratedClusterAsync(ConnectionPurpose.Schema);
        var creation = cluster.NamespaceDatabaseCreations
            .Where(row => row.EventStore == identity.EventStore && row.Namespace == identity.BindingNamespace && row.CreationId == creationId);
        if (await stillRemoving()) await creation.ExecuteDeleteAsync();
    }

    async Task EnsureDerivedSqliteNamespace(SqlTarget target, CancellationToken cancellationToken)
    {
        if (!CanCreateSchema || target.DerivedNamespace is not { } identity) return;
        if (HasUnsafeSqliteIdentity(identity)) return;
        var builder = new SqliteConnectionStringBuilder(target.ConnectionString);
        if (builder.Mode != SqliteOpenMode.ReadWriteCreate) return;
        var path = SqliteDropPath(target.ConnectionString);
        if (path.Length == 0 || File.Exists(path)) return;

        try
        {
            // Claim the path exclusively. A racing creator or an existing empty file must not confer ownership.
            await using var file = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.ReadWrite);
        }
        catch (IOException) when (File.Exists(path))
        {
            return;
        }

        await RecordNamespaceCreation(identity, path, cancellationToken);
    }
}
