// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Linq;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents an <see cref="ISink"/> for a rehearsal or branch, reading through to its origin and writing only to itself.
/// </summary>
/// <param name="own">The sink of the rehearsal's or branch's own, suffixed, container.</param>
/// <param name="origin">The sink of the origin: main's sink, or another <see cref="OverlaySink"/> for a branch of a rehearsal.</param>
/// <param name="tombstones">The <see cref="OverlayTombstones"/> of the rehearsal or branch for the container.</param>
/// <remarks>
/// <para>
/// Reads look in the rehearsal or branch first, then in its origin, and from there on to main. An instance the rehearsal
/// or branch removed has a tombstone and is not read through. The origin is read in its primary container, so a replay
/// running there is never seen half way.
/// </para>
/// <para>
/// Writes only ever reach the rehearsal's or branch's own container. The first write to an instance that so far only
/// exists in the origin copies the whole instance across with <see cref="ISink.ReplaceIsolated"/> before the change is
/// applied, so the change lands on the full instance rather than creating a partial one. Bookkeeping that belongs to the
/// origin's sequence, such as its last handled sequence number, is left behind. Changes that span instances, joins and
/// removing a child from every instance, copy every origin instance they touch first. Removing an instance writes a tombstone.
/// </para>
/// <para>
/// Replays of an overlay are refused for now: a replay writes to a separate container that the copy-on-first-write
/// cannot reach, and rebuilding the copies of a rehearsal or branch is its own operation.
/// </para>
/// </remarks>
public class OverlaySink(ISink own, ISink origin, OverlayTombstones tombstones) : ISink
{
    /// <summary>
    /// How many origin instances are read at a time when looking for the instances a join touches.
    /// </summary>
    const int ScanPageSize = 500;

    static readonly string[] _originBookkeeping =
    [
        WellKnownProperties.LastHandledEventSequenceNumber,
        WellKnownProperties.Revision,
        WellKnownProperties.Incarnation,
        WellKnownProperties.LastHandledByNamespace
    ];

    /// <inheritdoc/>
    public SinkTypeId TypeId => own.TypeId;

    /// <inheritdoc/>
    public bool SupportsIsolatedReplace => own.SupportsIsolatedReplace;

    /// <inheritdoc/>
    public bool IsInBulkMode => own.IsInBulkMode;

    /// <inheritdoc/>
    public async Task EnsureProvenance()
    {
        await own.EnsureProvenance();
        await origin.EnsureProvenance();
    }

    /// <inheritdoc/>
    public async Task<IsolatedReplaceResult> ReplaceIsolated(Key key, ExpandoObject? state, EventSequenceNumber watermark)
    {
        var result = await own.ReplaceIsolated(key, state, watermark);
        if (result == IsolatedReplaceResult.Superseded)
        {
            return result;
        }

        await (state is null ? tombstones.MarkRemoved(key) : tombstones.Restore(key));
        return result;
    }

    /// <inheritdoc/>
    public Task<ExpandoObject?> FindOrDefault(Key key) => FindOrDefault(key, SinkWriteMode.Always);

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindOrDefault(Key key, SinkWriteMode mode)
    {
        EnsureSupported(mode);
        return await own.FindOrDefault(key, mode) ?? await ReadThrough(key);
    }

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindInPrimaryOrDefault(Key key) =>
        await own.FindInPrimaryOrDefault(key) ?? await ReadThrough(key);

    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue)
    {
        var mine = await own.TryFindRootKeyByChildValue(childPropertyPath, childValue);
        if (mine.TryGetValue(out _))
        {
            return mine;
        }

        var theirs = await origin.TryFindRootKeyByChildValue(childPropertyPath, childValue);
        return theirs.TryGetValue(out var key) && !await IsShadowedOrRemoved(key) ? theirs : Option<Key>.None();
    }

    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValueInRoot(PropertyPath childPropertyPath, object childValue, Key rootKey)
    {
        if (await own.FindOrDefault(rootKey) is not null)
        {
            return await own.TryFindRootKeyByChildValueInRoot(childPropertyPath, childValue, rootKey);
        }

        return await tombstones.IsRemoved(rootKey)
            ? Option<Key>.None()
            : await origin.TryFindRootKeyByChildValueInRoot(childPropertyPath, childValue, rootKey);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<Key>> FindKeysHoldingChild(ChildRemovedFromAll childRemoved)
    {
        var mine = await own.FindKeysHoldingChild(childRemoved);
        var keys = new List<Key>(mine);
        var known = mine.Select(OverlayKeys.Canonical).ToHashSet(StringComparer.Ordinal);
        foreach (var key in await origin.FindKeysHoldingChild(childRemoved))
        {
            if (known.Add(OverlayKeys.Canonical(key)) && !await IsShadowedOrRemoved(key))
            {
                keys.Add(key);
            }
        }

        return keys;
    }

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber) =>
        ApplyChanges(key, changeset, eventSequenceNumber, SinkWriteMode.Always);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        Write(key, changeset, eventSequenceNumber, mode, (writeMode) => own.ApplyChanges(key, changeset, eventSequenceNumber, writeMode));

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChangesImmediately(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        Write(key, changeset, eventSequenceNumber, mode, (writeMode) => own.ApplyChangesImmediately(key, changeset, eventSequenceNumber, writeMode));

    /// <inheritdoc/>
    public Task BeginBulk() => own.BeginBulk();

    /// <inheritdoc/>
    public Task ResumeBulk() => own.ResumeBulk();

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk() => own.FlushBulk();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk() => own.EndBulk();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(CancellationToken cancellationToken) => own.EndBulk(cancellationToken);

    /// <inheritdoc/>
    /// <exception cref="OverlayReplayNotSupported">Always; a rehearsal's or branch's copies are rebuilt by their own operation.</exception>
    public Task BeginReplay(ReplayContext context) => throw new OverlayReplayNotSupported(context.ContainerName);

    /// <inheritdoc/>
    /// <exception cref="OverlayReplayNotSupported">Always; a rehearsal's or branch's copies are rebuilt by their own operation.</exception>
    public Task ResumeReplay(ReplayContext context) => throw new OverlayReplayNotSupported(context.ContainerName);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context) => own.EndReplay(context);

    /// <inheritdoc/>
    public Task LeaveReplay() => own.LeaveReplay();

    /// <inheritdoc/>
    public async Task Remove(ReadModelContainerName containerName)
    {
        await own.Remove(containerName);
        await tombstones.Clear();
    }

    /// <inheritdoc/>
    public async Task PrepareInitialRun()
    {
        await own.PrepareInitialRun();
        await tombstones.Clear();
    }

    /// <inheritdoc/>
    public Task EnsureIndexes() => own.EnsureIndexes();

    /// <inheritdoc/>
    public Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        GetInstances(occurrence, skip, take, ReadModelInstanceVisibility.InitializedOnly);

    /// <inheritdoc/>
    /// <remarks>
    /// The instances are the origin's, in the origin's order, with every instance the rehearsal or branch changed in
    /// place of the origin's, without the ones it removed, followed by the instances only it has. Building that view reads
    /// both containers in full.
    /// </remarks>
    public async Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        if (occurrence is not null)
        {
            return await own.GetInstances(occurrence, skip, take, visibility);
        }

        var merged = Merge(await ReadAll(own, visibility), await ReadAll(origin, visibility), await tombstones.All());
        return new ReadModelInstances([.. merged.Skip(skip).Take(take)], merged.Count);
    }

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        ObserveInstances(occurrence, skip, take, ReadModelInstanceVisibility.InitializedOnly);

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        if (occurrence is not null)
        {
            return own.ObserveInstances(occurrence, skip, take, visibility);
        }

        return own.ObserveInstances(null, 0, int.MaxValue, visibility)
            .CombineLatest(origin.ObserveInstances(null, 0, int.MaxValue, visibility))
            .Select(pair => Observable.FromAsync(async () =>
            {
                var merged = Merge([.. pair.First], [.. pair.Second], await tombstones.All());
                return merged.Skip(skip).Take(take).ToArray().AsEnumerable();
            }))
            .Concat();
    }

    static void EnsureSupported(SinkWriteMode mode)
    {
        if (mode == SinkWriteMode.FencedGlobal)
        {
            throw new FencedWriteNotSupportedException("a rehearsal or branch keeps its own copies of read models and never writes to the globally scoped instance");
        }
    }

    static ExpandoObject Copyable(ExpandoObject instance)
    {
        var copy = instance.Clone();
        var properties = (IDictionary<string, object?>)copy;
        foreach (var property in _originBookkeeping)
        {
            properties.Remove(property);
        }

        return copy;
    }

    static string? IdOf(ExpandoObject instance) =>
        ((IDictionary<string, object?>)instance).TryGetValue("id", out var id) && id is not null
            ? OverlayKeys.Canonical(new Key(id, ArrayIndexers.NoIndexers))
            : null;

    static List<ExpandoObject> Merge(IReadOnlyList<ExpandoObject> mine, IReadOnlyList<ExpandoObject> theirs, IReadOnlySet<string> removed)
    {
        var mineById = new Dictionary<string, ExpandoObject>(StringComparer.Ordinal);
        foreach (var instance in mine)
        {
            if (IdOf(instance) is { } id)
            {
                mineById[id] = instance;
            }
        }

        var merged = new List<ExpandoObject>(mine.Count + theirs.Count);
        var placed = new HashSet<string>(StringComparer.Ordinal);
        foreach (var instance in theirs)
        {
            var id = IdOf(instance);
            if (id is not null && mineById.TryGetValue(id, out var shadow))
            {
                merged.Add(shadow);
                placed.Add(id);
            }
            else if (id is null || !removed.Contains(id))
            {
                merged.Add(instance);
            }
        }

        merged.AddRange(mine.Where(instance => IdOf(instance) is not { } id || !placed.Contains(id)));
        return merged;
    }

    static async Task<IReadOnlyList<ExpandoObject>> ReadAll(ISink sink, ReadModelInstanceVisibility visibility)
    {
        var all = new List<ExpandoObject>();
        while (true)
        {
            var page = (await sink.GetInstances(null, all.Count, ScanPageSize, visibility)).Instances.ToArray();
            all.AddRange(page);
            if (page.Length < ScanPageSize)
            {
                return all;
            }
        }
    }

    static bool Holds(object? value, IPropertyPathSegment[] path, int index, object target)
    {
        if (value is null)
        {
            return false;
        }

        if (index == path.Length)
        {
            return string.Equals(OverlayKeys.Canonical(new Key(value, ArrayIndexers.NoIndexers)), OverlayKeys.Canonical(new Key(target, ArrayIndexers.NoIndexers)), StringComparison.Ordinal);
        }

        return value switch
        {
            IDictionary<string, object?> properties => properties.TryGetValue(path[index].Value, out var next) && Holds(next, path, index + 1, target),
            System.Collections.IEnumerable items and not string => items.Cast<object?>().Any(item => Holds(item, path, index, target)),
            _ => false
        };
    }

    static bool IsAfterFirst(EventSequenceNumber eventSequenceNumber) =>
        eventSequenceNumber.IsActualValue && eventSequenceNumber.Value > EventSequenceNumber.First.Value;

    static EventSequenceNumber WatermarkBefore(EventSequenceNumber eventSequenceNumber) =>
        IsAfterFirst(eventSequenceNumber) ? eventSequenceNumber - 1 : EventSequenceNumber.First;

    async Task<ExpandoObject?> ReadThrough(Key key) =>
        await tombstones.IsRemoved(key) ? null : await origin.FindInPrimaryOrDefault(key);

    async Task<bool> IsShadowedOrRemoved(Key key) =>
        await own.FindOrDefault(key) is not null || await tombstones.IsRemoved(key);

    async Task<IEnumerable<FailedPartition>> Write(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode,
        Func<SinkWriteMode, Task<IEnumerable<FailedPartition>>> write)
    {
        EnsureSupported(mode);
        var changes = changeset.Changes.ToArray();
        var removed = changeset.HasBeenRemoved();
        var touchesKey = !changes.All(change => change is Joined { ArrayIndexers.IsEmpty: true, HasKeyedFrom: false });
        var wasRemoved = await tombstones.IsRemoved(key);

        var copied = !removed && touchesKey && !wasRemoved && await CopyOnFirstWrite(key, eventSequenceNumber);
        await CopyInstancesTouchedAcross(changes, eventSequenceNumber);

        // A copy is recorded just before the event that caused it, so the event itself still advances the watermark.
        // At the very first position of the sequence nothing can come before it, and nothing of the rehearsal or branch
        // has been applied to the copy yet, so there is nothing for a guard to protect.
        var writeMode = copied && !IsAfterFirst(eventSequenceNumber) ? SinkWriteMode.Always : mode;
        var failed = await write(writeMode);

        if (removed)
        {
            await tombstones.MarkRemoved(key);
        }
        else if (wasRemoved && touchesKey)
        {
            await tombstones.Restore(key);
        }

        return failed;
    }

    async Task<bool> CopyOnFirstWrite(Key key, EventSequenceNumber eventSequenceNumber)
    {
        if (await own.FindOrDefault(key) is not null)
        {
            return false;
        }

        var instance = await origin.FindInPrimaryOrDefault(key);
        if (instance is null)
        {
            return false;
        }

        await own.ReplaceIsolated(key, Copyable(instance), WatermarkBefore(eventSequenceNumber));
        return true;
    }

    async Task CopyInstancesTouchedAcross(IEnumerable<Change> changes, EventSequenceNumber eventSequenceNumber)
    {
        foreach (var change in changes)
        {
            var touched = change switch
            {
                Joined joined when joined.Changes.Any() => await ScanOrigin(joined.OnProperty, joined.Key),
                ChildRemovedFromAll childRemoved => await InstancesOf(await origin.FindKeysHoldingChild(childRemoved)),
                _ => []
            };

            foreach (var (key, instance) in touched)
            {
                if (!await IsShadowedOrRemoved(key))
                {
                    await own.ReplaceIsolated(key, Copyable(instance), WatermarkBefore(eventSequenceNumber));
                }
            }
        }
    }

    async Task<IReadOnlyList<(Key Key, ExpandoObject Instance)>> InstancesOf(IEnumerable<Key> keys)
    {
        var instances = new List<(Key, ExpandoObject)>();
        foreach (var key in keys)
        {
            if (await origin.FindInPrimaryOrDefault(key) is { } instance)
            {
                instances.Add((key, instance));
            }
        }

        return instances;
    }

    async Task<IReadOnlyList<(Key Key, ExpandoObject Instance)>> ScanOrigin(PropertyPath path, object value)
    {
        var segments = path.Segments.ToArray();
        var all = await ReadAll(origin, ReadModelInstanceVisibility.IncludeUninitialized);
        return
        [
            .. all
                .Where(instance => Holds(instance, segments, 0, value))
                .Select(instance => (Instance: instance, Id: ((IDictionary<string, object?>)instance).TryGetValue("id", out var id) ? id : null))
                .Where(match => match.Id is not null)
                .Select(match => (new Key(match.Id!, ArrayIndexers.NoIndexers), match.Instance))
        ];
    }
}
