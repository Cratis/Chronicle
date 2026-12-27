// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Defines how to reach the <see cref="IProjectionsService"/> running on one particular silo.
/// </summary>
public interface IProjectionsServiceOnSilo
{
    /// <summary>
    /// Get the <see cref="IProjectionsService"/> of a silo.
    /// </summary>
    /// <param name="silo">The <see cref="SiloAddress"/> of the silo.</param>
    /// <returns>The <see cref="IProjectionsService"/>.</returns>
    IProjectionsService Get(SiloAddress silo);
}
