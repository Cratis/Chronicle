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
    /// The suffix of the container name a replay keeps its tombstones under; no container name has it.
    /// </summary>
    const string ReplayContainerSuffix = "#replay";

    /// <summary>
    /// Gets the <see cref="BranchSuffix"/> of the rehearsal or branch.
    /// </summary>
    public BranchSuffix Suffix => suffix;

    /// <summary>
    /// Gets the <see cref="ReadModelContainerName"/> of the container, as main names it.
    /// </summary>
    public ReadModelContainerName Container => container;

    /// <summary>
    /// Check whether an instance has been removed in the rehearsal or branch.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>True if it has been removed.</returns>
    public Task<bool> IsRemoved(Key key) => storage.Contains(suffix, container, OverlayKeys.Canonical(key));

    /// <summary>
    /// Gets the tombstones a replay of the container records, kept apart until the replay ends.
    /// </summary>
    /// <returns>The <see cref="OverlayTombstones"/> of the replay.</returns>
    public OverlayTombstones ForReplay() => new(storage, suffix, new($"{container.Value}{ReplayContainerSuffix}"));

    /// <summary>
    /// Make the tombstones a replay recorded the container's: every instance either removed is removed, and no splice
    /// point is kept, since the replay rebuilt every instance from the whole event log.
    /// </summary>
    /// <param name="replay">The <see cref="OverlayTombstones"/> of the replay.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// An instance the replay holds is read from the rehearsal or branch first, so its tombstone does nothing; one it does not
    /// hold was removed, by the rehearsal or branch or by its origin, or never existed at the fork point of a branch, and
    /// must stay hidden.
    /// </remarks>
    public async Task TakeFrom(OverlayTombstones replay)
    {
        var removed = new HashSet<string>(await All(), StringComparer.Ordinal);
        removed.UnionWith(await replay.All());
        await Clear();
        foreach (var key in removed)
        {
            await storage.Add(suffix, container, key);
        }

        await replay.Clear();
    }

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
