// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Branches;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents the tombstones of one rehearsal or branch for one read model container.
/// </summary>
/// <param name="storage">The <see cref="IBranchTombstoneStorage"/> holding them.</param>
/// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
/// <param name="container">The <see cref="ReadModelContainerName"/> as main has it.</param>
public class OverlayTombstones(IBranchTombstoneStorage storage, BranchSuffix suffix, ReadModelContainerName container)
{
    /// <summary>
    /// Check whether an instance has been removed in the rehearsal or branch.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>True if it has been removed.</returns>
    public Task<bool> IsRemoved(Key key) => storage.Contains(suffix, container, OverlayKeys.Canonical(key));

    /// <summary>
    /// Get the canonical keys of every removed instance.
    /// </summary>
    /// <returns>The canonical keys.</returns>
    public Task<IReadOnlySet<string>> All() => storage.GetAll(suffix, container);

    /// <summary>
    /// Record that an instance was removed in the rehearsal or branch.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>Awaitable task.</returns>
    public Task MarkRemoved(Key key) => storage.Add(suffix, container, OverlayKeys.Canonical(key));

    /// <summary>
    /// Forget the tombstone of an instance the rehearsal or branch created again.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>Awaitable task.</returns>
    public Task Restore(Key key) => storage.Remove(suffix, container, OverlayKeys.Canonical(key));

    /// <summary>
    /// Forget every tombstone, because the rehearsal's or branch's copy of the container was removed.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public Task Clear() => storage.Clear(suffix, container);

    /// <summary>
    /// Get the splice point of an instance a live rehearsal copied from production.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>The sequence number in production of the last event the copy holds, or null when none was recorded.</returns>
    public Task<EventSequenceNumber?> SplicePointOf(Key key) => storage.GetSplicePoint(suffix, container, OverlayKeys.Canonical(key));

    /// <summary>
    /// Record the splice point of an instance a live rehearsal copied from production.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="splicePoint">The sequence number in production of the last event the copy holds.</param>
    /// <returns>Awaitable task.</returns>
    public Task RecordSplicePoint(Key key, EventSequenceNumber splicePoint) => storage.SetSplicePoint(suffix, container, OverlayKeys.Canonical(key), splicePoint);
}
