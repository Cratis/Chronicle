// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver.Core.Clusters;
using MongoDB.Driver.Core.Configuration;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Exposes the shared cluster's metadata without transferring ownership to a database handle.
/// </summary>
/// <param name="inner">The shared cluster.</param>
/// <param name="release">The release state of the originating database handle.</param>
internal sealed class ReleasableMongoCluster(ICluster inner, MongoDatabaseRelease release) : ICluster
{
    /// <inheritdoc/>
    public ClusterId ClusterId => Guarded().ClusterId;

    /// <inheritdoc/>
    public ClusterDescription Description => Guarded().Description;

    /// <inheritdoc/>
    public ClusterSettings Settings => Guarded().Settings;

    /// <inheritdoc/>
    public void Dispose()
    {
        // The shared driver client owns the cluster.
    }

    ICluster Guarded()
    {
        release.ThrowIfUnavailable();
        return inner;
    }
}
