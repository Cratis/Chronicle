// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Releases;

/// <summary>The cluster compatibility floor for storing projection futures as event references.</summary>
public static class ProjectionFutureReferenceFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <returns>True when projection futures may be stored as references; otherwise false.</returns>
    /// <remarks>
    /// The silos can run different releases, as long as every one of them can resolve references. A later rolling upgrade therefore
    /// keeps storing references.
    /// </remarks>
    public static bool IsReached(IClusterReleases? releases) =>
        ClusterReleaseFloor.IsReached(releases, ClusterReleaseBoundary.ProjectionFutureReferences);
}
