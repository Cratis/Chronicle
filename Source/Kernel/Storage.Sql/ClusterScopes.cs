// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Cluster;

namespace Cratis.Chronicle.Storage.Sql;

/// <summary>
/// Provides cluster scope acquisition for startup, background and lease operations.
/// </summary>
internal static class ClusterScopes
{
    /// <summary>
    /// Requests the startup retry budget for the built-in database. Custom <see cref="IDatabase"/> implementations
    /// keep their own scope acquisition.
    /// </summary>
    /// <param name="database">The cluster database provider.</param>
    /// <param name="cancellationToken">Cancels preparing the built-in cluster database.</param>
    /// <returns>The prepared scope.</returns>
    internal static Task<DbContextScope<ClusterDbContext>> ClusterWithStartupRetry(this IDatabase database, CancellationToken cancellationToken = default) =>
        database is Database sql ? sql.Cluster(cancellationToken) : database.Cluster();
}
