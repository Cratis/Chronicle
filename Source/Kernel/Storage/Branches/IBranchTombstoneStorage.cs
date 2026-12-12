// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Branches;

/// <summary>
/// Defines the storage of tombstones: the read model instances a rehearsal or branch removed although its origin still has them.
/// </summary>
/// <remarks>
/// A rehearsal or branch never writes to its origin, so removing an instance it only reads through cannot delete
/// anything. The tombstone is what hides the origin's instance from the rehearsal or branch from then on. Keys are
/// given in their canonical text form (see <see cref="Sinks.Overlays.OverlayKeys"/>).
/// <para>
/// The same storage keeps the splice points of a live rehearsal: for an instance it copied from production that already
/// held production's changes after the rehearsal's watermark, the last of production's events the copy holds. The copies
/// of production's events up to it are not applied to the instance again.
/// </para>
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
    /// Get the splice point of an instance a live rehearsal copied from production.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <param name="key">The canonical key of the instance.</param>
    /// <returns>The sequence number in production of the last event the copy holds, or null when none was recorded.</returns>
    Task<EventSequenceNumber?> GetSplicePoint(BranchSuffix suffix, ReadModelContainerName container, string key);

    /// <summary>
    /// Record the splice point of an instance a live rehearsal copied from production.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <param name="key">The canonical key of the instance.</param>
    /// <param name="splicePoint">The sequence number in production of the last event the copy holds.</param>
    /// <returns>Awaitable task.</returns>
    Task SetSplicePoint(BranchSuffix suffix, ReadModelContainerName container, string key, EventSequenceNumber splicePoint);

    /// <summary>
    /// Forget every tombstone and splice point of a rehearsal or branch for a container, because its copy of the container was removed.
    /// </summary>
    /// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
    /// <returns>Awaitable task.</returns>
    Task Clear(BranchSuffix suffix, ReadModelContainerName container);
}
