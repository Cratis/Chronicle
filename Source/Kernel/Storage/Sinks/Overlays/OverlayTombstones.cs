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
/// <param name="keptTime">Gets the number the store of the instances keeps for a time, or null when it keeps every digit.</param>
/// <remarks>
/// A key that is a time used to be recorded by its default text, which several instances can share. That text is still
/// looked for when reading, so what was recorded then keeps applying to every instance it can stand for. It is never
/// written or removed for a single instance, since it does not tell which one it was recorded for.
/// </remarks>
public class OverlayTombstones(IBranchTombstoneStorage storage, BranchSuffix suffix, ReadModelContainerName container, Func<object, long>? keptTime = null)
{
    /// <summary>
    /// The suffix of the container name a replay keeps its tombstones under; no container name has it.
    /// </summary>
    const string ReplayContainerSuffix = "#replay";

    readonly Func<object, long> _keptTime = keptTime ?? TimeValues.Ticks;

    /// <summary>
    /// Gets the <see cref="BranchSuffix"/> of the rehearsal or branch.
    /// </summary>
    public BranchSuffix Suffix => suffix;

    /// <summary>
    /// Gets the <see cref="ReadModelContainerName"/> of the container, as main names it.
    /// </summary>
    public ReadModelContainerName Container => container;

    /// <summary>
    /// Gets the same tombstones, telling keys that are times apart the way a sink keeps them.
    /// </summary>
    /// <param name="sink">The <see cref="ISink"/> holding the instances.</param>
    /// <returns>The <see cref="OverlayTombstones"/> for the sink.</returns>
    public OverlayTombstones KeptBy(ISink sink) => new(storage, suffix, container, sink.KeptTime);

    /// <summary>
    /// Gets the text the key of an instance is recorded by.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>The canonical key.</returns>
    public string TextOf(Key key) => OverlayKeys.Canonical(key, _keptTime);

    /// <summary>
    /// Check whether an instance has been removed in the rehearsal or branch.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>True if it has been removed.</returns>
    public async Task<bool> IsRemoved(Key key)
    {
        var text = TextOf(key);
        return await storage.Contains(suffix, container, text) ||
            (HasOtherDefaultText(key, text, out var defaultText) && await storage.Contains(suffix, container, defaultText));
    }

    /// <summary>
    /// Check whether an instance is among the removed instances.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="removed">The canonical keys of every removed instance, from <see cref="All"/>.</param>
    /// <returns>True if it has been removed.</returns>
    public bool IsAmong(Key key, IReadOnlySet<string> removed)
    {
        var text = TextOf(key);
        return removed.Contains(text) || (HasOtherDefaultText(key, text, out var defaultText) && removed.Contains(defaultText));
    }

    /// <summary>
    /// Gets the tombstones a replay of the container records, kept apart until the replay ends.
    /// </summary>
    /// <returns>The <see cref="OverlayTombstones"/> of the replay.</returns>
    public OverlayTombstones ForReplay() => new(storage, suffix, new($"{container.Value}{ReplayContainerSuffix}"), _keptTime);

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
    public Task MarkRemoved(Key key) => storage.Add(suffix, container, TextOf(key));

    /// <summary>
    /// Forget the tombstone of an instance the rehearsal or branch created again.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>Awaitable task.</returns>
    public Task Restore(Key key) => storage.Remove(suffix, container, TextOf(key));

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
    public async Task<EventSequenceNumber?> SplicePointOf(Key key)
    {
        var text = TextOf(key);
        var splicePoint = await storage.GetSplicePoint(suffix, container, text);
        return splicePoint is null && HasOtherDefaultText(key, text, out var defaultText)
            ? await storage.GetSplicePoint(suffix, container, defaultText)
            : splicePoint;
    }

    /// <summary>
    /// Record the splice point of an instance a live rehearsal copied from production.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="splicePoint">The sequence number in production of the last event the copy holds.</param>
    /// <returns>Awaitable task.</returns>
    public Task RecordSplicePoint(Key key, EventSequenceNumber splicePoint) => storage.SetSplicePoint(suffix, container, TextOf(key), splicePoint);

    static bool HasOtherDefaultText(Key key, string text, out string defaultText)
    {
        defaultText = OverlayKeys.DefaultText(key);
        return !string.Equals(defaultText, text, StringComparison.Ordinal);
    }
}
