// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Sys;

namespace Cratis.Chronicle.Releases;

/// <summary>The cluster compatibility floor for storing PostgreSQL DateTime read-model columns as instants.</summary>
/// <param name="releases">The releases reported for the cluster.</param>
public sealed class PostgreSqlDateTimeColumnFloor(Func<IClusterReleases> releases) : IPostgreSqlDateTimeColumnGate
{
    /// <inheritdoc/>
    public bool IsReached()
    {
        var summary = releases().Summarize();
        return summary is { Unpublished: 0, Omitted: 0 } && summary.Releases.Count > 0 &&
            summary.Releases.All(entry => !KernelVersion.IsKnown(entry.Release) || entry.Release >= ClusterReleaseBoundary.PostgreSqlDateTimeKeys);
    }
}
