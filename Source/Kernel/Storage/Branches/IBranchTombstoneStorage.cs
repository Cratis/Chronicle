// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Branches;

/// <summary>
/// Defines the storage of tombstones: the read model instances a rehearsal or branch removed although its origin still has them.
/// </summary>
/// <remarks>
/// A rehearsal or branch never writes to its origin, so removing an instance it only reads through cannot delete
/// anything. The tombstone is what hides the origin's instance from the rehearsal or branch from then on. Keys are
/// given in their canonical text form (see <see cref="Sinks.Overlays.OverlayKeys"/>).
/// </remarks>
public interface IBranchTombstoneStorage
{
    /// <summary>
    /// Check whether an instance has been removed in a rehearsal or branch.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <param name="key">The canonical key of the instance.</param>
    /// <returns>True if there is a tombstone for it.</returns>
    Task<bool> Contains(BranchSuffix suffix, ReadModelContainerName container, string key);

    /// <summary>
    /// Get the keys of every instance removed in a rehearsal or branch for a container.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <returns>The canonical keys.</returns>
    Task<IReadOnlySet<string>> GetAll(BranchSuffix suffix, ReadModelContainerName container);

    /// <summary>
    /// Record that an instance was removed in a rehearsal or branch.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <param name="key">The canonical key of the instance.</param>
    /// <returns>Awaitable task.</returns>
    Task Add(BranchSuffix suffix, ReadModelContainerName container, string key);

    /// <summary>
    /// Forget the tombstone of an instance, because the rehearsal or branch created it again.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <param name="key">The canonical key of the instance.</param>
    /// <returns>Awaitable task.</returns>
    Task Remove(BranchSuffix suffix, ReadModelContainerName container, string key);

    /// <summary>
    /// Forget every tombstone of a rehearsal or branch for a container, because its copy of the container was removed.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <returns>Awaitable task.</returns>
    Task Clear(BranchSuffix suffix, ReadModelContainerName container);
}
