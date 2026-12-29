// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Releases;

/// <summary>The cluster compatibility floor for parking projection futures.</summary>
public static class ProjectionFutureParkingFloor
{
    /// <summary>
    /// Gets whether the floor is reached.
    /// </summary>
    /// <param name="releases">The <see cref="IClusterReleases"/> that knows the release of every silo, or null when it is not known.</param>
    /// <returns>True when projection futures may be parked; otherwise false.</returns>
    /// <remarks>
    /// It is above the floor for references, so a future may always be converted to a reference while parking is allowed.
    /// </remarks>
    public static bool IsReached(IClusterReleases? releases) =>
        ClusterReleaseFloor.IsReached(releases, ClusterReleaseBoundary.ProjectionFutureParking);
}
