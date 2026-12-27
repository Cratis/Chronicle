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
/// Everything is recorded by the default text of the key, which is the only one earlier kernels sharing the storage look
/// for. Instances whose keys are times can share that text, and what is recorded for one of them then applies to all of
/// them. The exact text, which tells them apart, is read and kept up to date where a later kernel recorded it, but never
/// added, so that a kernel recording by it can be replaced by this one.
/// </remarks>
public class OverlayTombstones(IBranchTombstoneStorage storage, BranchSuffix suffix, ReadModelContainerName container, Func<object, long>? keptTime = null)
{
    /// <summary>
    /// The suffix of the container name a replay keeps its tombstones under; no container name has it.
    /// </summary>
    const string ReplayContainerSuffix = "#replay";

    readonly Func<object, long> _keptTime = keptTime ?? TimeValues.Ticks;

    /// <summary>
    /// Asks the sink every time, since a replay can change how its container keeps times of day.
    /// </summary>
    readonly Func<bool> _keepsTimeOfDayAsText = () => false;

    OverlayTombstones(IBranchTombstoneStorage storage, BranchSuffix suffix, ReadModelContainerName container, Func<object, long> keptTime, Func<bool> keepsTimeOfDayAsText)
        : this(storage, suffix, container, keptTime) => _keepsTimeOfDayAsText = keepsTimeOfDayAsText;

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
    public OverlayTombstones KeptBy(ISink sink) =>
        new(storage, suffix, container, sink.KeptTime, () => sink.KeepsTimeOfDayAsText);

    /// <summary>
    /// Gets the exact text of the key of an instance, which tells it from every other instance the store keeps.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>The canonical key.</returns>
    /// <remarks>It is for matching instances with each other. What is recorded for an instance may be shared, see <see cref="IsRemoved"/>.</remarks>
    public string TextOf(Key key) => OverlayKeys.Canonical(key, _keptTime, _keepsTimeOfDayAsText());

    /// <summary>
    /// Check whether an instance has been removed in the rehearsal or branch.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>True if it has been removed.</returns>
    public async Task<bool> IsRemoved(Key key)
    {
        foreach (var text in TextsOf(key))
        {
            if (await storage.Contains(suffix, container, text))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Check whether an instance is among the removed instances.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="removed">The recorded keys of every removed instance, from <see cref="All"/>.</param>
    /// <returns>True if it has been removed.</returns>
    public bool IsAmong(Key key, IReadOnlySet<string> removed) => TextsOf(key).Any(removed.Contains);

    /// <summary>
    /// Gets the tombstones a replay of the container records, kept apart until the replay ends.
    /// </summary>
    /// <returns>The <see cref="OverlayTombstones"/> of the replay.</returns>
    public OverlayTombstones ForReplay() =>
        new(storage, suffix, new($"{container.Value}{ReplayContainerSuffix}"), _keptTime, _keepsTimeOfDayAsText);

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
    /// Get the recorded keys of every removed instance.
    /// </summary>
    /// <returns>The recorded keys.</returns>
    public Task<IReadOnlySet<string>> All() => storage.GetAll(suffix, container);

    /// <summary>
    /// Record that an instance was removed in the rehearsal or branch.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>Awaitable task.</returns>
    public Task MarkRemoved(Key key) => storage.Add(suffix, container, OverlayKeys.DefaultText(key));

    /// <summary>
    /// Forget the tombstone of an instance the rehearsal or branch created again.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Restore(Key key)
    {
        foreach (var text in TextsOf(key))
        {
            await storage.Remove(suffix, container, text);
        }
    }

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
    public async Task<EventSequenceNumber?> SplicePointOf(Key key) =>
        await ExactSplicePointOf(key) ?? await storage.GetSplicePoint(suffix, container, OverlayKeys.DefaultText(key));

    /// <summary>
    /// Record the splice point of an instance a live rehearsal copied from production.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="splicePoint">The sequence number in production of the last event the copy holds.</param>
    /// <returns>Awaitable task.</returns>
    public async Task RecordSplicePoint(Key key, EventSequenceNumber splicePoint)
    {
        await storage.SetSplicePoint(suffix, container, OverlayKeys.DefaultText(key), splicePoint);
        if (await ExactSplicePointOf(key) is not null)
        {
            await storage.SetSplicePoint(suffix, container, TextOf(key), splicePoint);
        }
    }

    async Task<EventSequenceNumber?> ExactSplicePointOf(Key key)
    {
        var text = TextOf(key);
        return text == OverlayKeys.DefaultText(key) ? null : await storage.GetSplicePoint(suffix, container, text);
    }

    IEnumerable<string> TextsOf(Key key) => new[] { OverlayKeys.DefaultText(key), TextOf(key) }.Distinct(StringComparer.Ordinal);
}
