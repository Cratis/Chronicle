// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Reactive.Linq;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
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
/// <param name="forkPoint">For a branch of main, the fork point: an origin instance known to be newer is never seen or copied.</param>
/// <param name="live">Whether this is the overlay of a live rehearsal, whose event log holds copies of production's events.</param>
/// <param name="replay">The <see cref="OverlayReplay"/> shared by every overlay of the read model, or null for one of its own.</param>
/// <param name="isReplayable">Checks whether the read model can be replayed in the rehearsal or branch, or null when it always can.</param>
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
/// A branch sees its origin as it was at the fork point. Before the origin changes an instance after the fork, the
/// version the branch must keep is handed to <see cref="Preserve"/>, which copies it unless the branch already has
/// its own, and an instance the origin creates after the fork is recorded as absent. For a branch of main the overlay
/// also never reads through to, or copies, an origin instance known to be newer than the fork point, so a copy taken
/// while the origin was changing it is never the newer version.
/// </para>
/// <para>
/// A live rehearsal's event log holds copies of production's events (see <see cref="BranchProvenance.Mirror"/>). Such an event
/// only changes instances the rehearsal has its own version of, changed or removed, and only when production's event is
/// newer than the copy: an instance the rehearsal reads through already shows production's change. It never copies an
/// instance from production, and a join reaches only the rehearsal's own instances. When an event of the rehearsal takes
/// an instance over, it records the instance's splice point: the event's watermark, or, when production's version already
/// holds production's events after it, the last of them. The copies of production's events up to the splice point are
/// never applied to the instance; the ones after it are.
/// </para>
/// <para>
/// The event log of a rehearsal or branch holds everything it sees of its origin: a branch reads its origin up to the
/// fork point, a rehearsal reads production's event log up to its first own event and copies of production's later
/// events. A replay rebuilds the read model from that whole sequence without reading through: every event is applied in
/// the order of the event log, to every instance, into the replay container of the rehearsal's or branch's own container.
/// That rebuilds every instance the rehearsal or branch sees, its own versions and the ones it read through alike, so
/// when the replay ends it holds its own version of each, and the copies of production's events apply to all of them
/// from then on. The removals the replay records are kept apart until it ends. Only read models built from the event log
/// can be replayed; the other event sequences of a rehearsal or branch start empty.
/// </para>
/// </remarks>
public class OverlaySink(
    ISink own,
    ISink origin,
    OverlayTombstones tombstones,
    EventSequenceNumber? forkPoint = null,
    bool live = false,
    OverlayReplay? replay = null,
    Func<Task<bool>>? isReplayable = null) : ISink
{
    /// <summary>
    /// How many origin instances are read at a time when looking for the instances a join touches.
    /// </summary>
    const int ScanPageSize = 500;

    static readonly ObjectComparer _comparer = new();

    static readonly string[] _originBookkeeping =
    [
        WellKnownProperties.LastHandledEventSequenceNumber,
        WellKnownProperties.Revision,
        WellKnownProperties.Incarnation,
        WellKnownProperties.LastHandledByNamespace
    ];

    readonly OverlayReplay _replay = replay ?? new();
    readonly OverlayTombstones _tombstones = tombstones.KeptBy(own);
    readonly OverlayTombstones _replayTombstones = tombstones.KeptBy(own).ForReplay();

    /// <inheritdoc/>
    public SinkTypeId TypeId => own.TypeId;

    /// <inheritdoc/>
    public bool KeepsTimeOfDayAsText => own.KeepsTimeOfDayAsText;

    /// <inheritdoc/>
    public bool SupportsIsolatedReplace => own.SupportsIsolatedReplace;

    /// <inheritdoc/>
    public bool IsInBulkMode => own.IsInBulkMode;

    /// <summary>
    /// Gets whether this is the overlay of a live rehearsal, whose event log holds copies of production's events.
    /// </summary>
    public bool IsLive => live;

    /// <summary>
    /// Gets whether the read model is being replayed, rebuilt from the whole event log without reading through.
    /// </summary>
    public bool IsReplaying => _replay.IsActive;

    /// <inheritdoc/>
    public long KeptTime(object time) => own.KeptTime(time);

    /// <inheritdoc/>
    public Task<bool> CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite write) =>
        write == ExactlyOnceWrite.Document ? own.CanGuaranteeExactlyOnceWrites(write) : Task.FromResult(false);

    /// <summary>
    /// Check whether an event changes an instance, following the rules of a live rehearsal.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="event">The event.</param>
    /// <returns>True for an event of the rehearsal itself, and for a copy of production's event when the rehearsal has its own version of the instance and the event is newer than its splice point.</returns>
    public async Task<bool> Applies(Key key, AppendedEvent @event) =>
        !live ||
        _replay.IsActive ||
        BranchProvenance.MirroredFrom(@event.Context.Causation) is not { } originSequenceNumber ||
        (!IsFromBeforeTheRehearsal(@event, originSequenceNumber) && await AppliesFromProduction(key, originSequenceNumber));

    /// <summary>
    /// Check whether the copy of a production event changes an instance the rehearsal owns.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="originSequenceNumber">The sequence number the event has in production.</param>
    /// <returns>True when the rehearsal has its own version of the instance and the event is newer than its splice point.</returns>
    public async Task<bool> AppliesFromProduction(Key key, EventSequenceNumber originSequenceNumber) =>
        await IsShadowedOrRemoved(key) && IsAfter(originSequenceNumber, await _tombstones.SplicePointOf(key));

    /// <summary>
    /// Get the splice point of an instance the rehearsal copied from production.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>The sequence number in production of the last event the copy holds after its watermark, or null when it holds none.</returns>
    public Task<EventSequenceNumber?> SplicePointOf(Key key) => _tombstones.SplicePointOf(key);

    /// <summary>
    /// Get the events of a batch a reducer folds into an instance, taking the instance over at the rehearsal's first event.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="events">The batch, in the order of the rehearsal's event log.</param>
    /// <returns>The events of the rehearsal, and the copies of production's events that still change the instance.</returns>
    /// <remarks>
    /// A reducer folds every event it is given into the state it reads. A copy of production's event is left out while
    /// the rehearsal reads the instance through, since production's version already holds it, and when the rehearsal's
    /// copy of the instance holds it already. The rehearsal's first event takes the instance over (see <see cref="TakeOver"/>),
    /// so the copies after it change the rehearsal's version. Outside a live rehearsal every event is folded.
    /// </remarks>
    public async Task<IReadOnlyList<AppendedEvent>> EventsToFold(Key key, IReadOnlyList<AppendedEvent> events)
    {
        if (!live || _replay.IsActive)
        {
            return events;
        }

        var folded = new List<AppendedEvent>(events.Count);
        var owned = await IsShadowedOrRemoved(key);
        var splicePoint = owned ? await _tombstones.SplicePointOf(key) : null;
        foreach (var @event in events)
        {
            if (BranchProvenance.MirroredFrom(@event.Context.Causation) is { } originSequenceNumber)
            {
                if (owned && !IsFromBeforeTheRehearsal(@event, originSequenceNumber) && IsAfter(originSequenceNumber, splicePoint))
                {
                    folded.Add(@event);
                }

                continue;
            }

            if (!owned)
            {
                await TakeOver(key, @event);
                owned = true;
                splicePoint = await _tombstones.SplicePointOf(key);
            }

            folded.Add(@event);
        }

        return folded;
    }

    /// <summary>
    /// Take an instance over from the origin for an event of the rehearsal or branch, copying it unless it already has its own.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="cause">The event of the rehearsal or branch about to change the instance.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// A reducer folds the state it reads. Taking the instance over before reading makes the state it folds, and the
    /// splice point that decides which of production's events still apply to it, come from the same copy.
    /// </remarks>
    public async Task TakeOver(Key key, AppendedEvent cause)
    {
        if (_replay.IsActive || await IsShadowedOrRemoved(key))
        {
            return;
        }

        await RecordTakeOver(key, cause, await origin.FindInPrimaryOrDefault(key));
        await CopyOnFirstWrite(key, cause.Context.SequenceNumber);
    }

    /// <summary>
    /// Keep the version of an instance the origin is about to change, unless the rehearsal or branch already has its own.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="originVersion">The instance as the origin has it before the change, or null when the origin does not have it.</param>
    /// <returns>True if the version was kept; false if the rehearsal or branch already had its own.</returns>
    /// <remarks>
    /// The copy is recorded before any event of the rehearsal or branch, so a write the rehearsal or branch made in the
    /// meantime supersedes it. An instance the origin does not have yet is recorded as removed, which hides the instance
    /// the origin is about to create.
    /// </remarks>
    public async Task<bool> Preserve(Key key, ExpandoObject? originVersion)
    {
        if (await IsShadowedOrRemoved(key))
        {
            return false;
        }

        if (originVersion is null)
        {
            await _tombstones.MarkRemoved(key);
            return true;
        }

        await own.ReplaceIsolated(key, Copyable(originVersion), EventSequenceNumber.First);
        return true;
    }

    /// <summary>
    /// Check whether the rehearsal or branch has its own version of an instance, changed or removed, so it no longer sees the origin's.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>True if it has its own version.</returns>
    public Task<bool> Shadows(Key key) => IsShadowedOrRemoved(key);

    /// <inheritdoc/>
    public async Task EnsureProvenance()
    {
        await own.EnsureProvenance();
        await origin.EnsureProvenance();
    }

    /// <inheritdoc/>
    public async Task<IsolatedReplaceResult> ReplaceIsolated(Key key, ExpandoObject? state, EventSequenceNumber watermark)
    {
        var isCreatedAgain = state is not null && await IsCreatedAgain(key);
        var result = await own.ReplaceIsolated(key, state, watermark);
        if (result == IsolatedReplaceResult.Superseded)
        {
            return result;
        }

        if (state is null)
        {
            await _tombstones.MarkRemoved(key);
        }
        else if (isCreatedAgain)
        {
            await _tombstones.Restore(key);
        }

        return result;
    }

    /// <inheritdoc/>
    /// <remarks>
    /// An instance only visible through the origin is unknown, since the origin can have moved past the fork.
    /// </remarks>
    public async Task<LastHandledPosition> GetLastHandledPosition(Key key)
    {
        var mine = await own.GetLastHandledPosition(key);
        if (mine.Outcome != LastHandledPositionOutcome.NoRow || await tombstones.IsRemoved(key))
        {
            return mine;
        }

        var theirs = await origin.FindInPrimaryOrDefault(key);
        return theirs is null || IsNewerThanFork(theirs) ? mine : LastHandledPosition.Unknown;
    }

    /// <inheritdoc/>
    public Task<ExpandoObject?> FindOrDefault(Key key) => FindOrDefault(key, SinkWriteMode.Always);

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindOrDefault(Key key, SinkWriteMode mode)
    {
        EnsureSupported(mode);
        var mine = await own.FindOrDefault(key, mode);
        return mine is not null || _replay.IsActive ? mine : await ReadThrough(key);
    }

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindInPrimaryOrDefault(Key key) =>
        await own.FindInPrimaryOrDefault(key) ?? await ReadThrough(key);

    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue)
    {
        var mine = await own.TryFindRootKeyByChildValue(childPropertyPath, childValue);
        if (_replay.IsActive || mine.TryGetValue(out _))
        {
            return mine;
        }

        var theirs = await origin.TryFindRootKeyByChildValue(childPropertyPath, childValue);
        return theirs.TryGetValue(out var key) && !await IsShadowedOrRemoved(key) ? theirs : Option<Key>.None();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// A join writes to the overlay's own container, so the own sink answers with its own predicate. In a live run the
    /// join first copies the origin's instances it reaches that the overlay does not own and that existed at the fork,
    /// so one of those is a match as well when the own sink's join write would match it after the copy. Finding an instance
    /// compares loosely, so it alone does not tell. A replay sees only its own instances.
    /// </remarks>
    public async Task<bool> HasJoinMatch(PropertyPath joinOnProperty, object joinValue)
    {
        if (await own.HasJoinMatch(joinOnProperty, joinValue))
        {
            return true;
        }

        if (_replay.IsActive)
        {
            return false;
        }

        foreach (var (key, instance) in await Scan(origin, joinOnProperty, joinValue))
        {
            if (!await IsShadowedOrRemoved(key) && !IsNewerThanFork(instance) &&
                await own.WouldMatchJoin(joinOnProperty, joinValue, key, instance))
            {
                return true;
            }
        }

        return false;
    }

    /// <inheritdoc/>
    public Task<bool> WouldMatchJoin(PropertyPath joinOnProperty, object joinValue, Key key, ExpandoObject instance) =>
        own.WouldMatchJoin(joinOnProperty, joinValue, key, instance);

    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValueInRoot(PropertyPath childPropertyPath, object childValue, Key rootKey)
    {
        if (_replay.IsActive || await own.FindOrDefault(rootKey) is not null)
        {
            return await own.TryFindRootKeyByChildValueInRoot(childPropertyPath, childValue, rootKey);
        }

        return await _tombstones.IsRemoved(rootKey)
            ? Option<Key>.None()
            : await origin.TryFindRootKeyByChildValueInRoot(childPropertyPath, childValue, rootKey);
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<Key>> FindKeysHoldingChild(ChildRemovedFromAll childRemoved)
    {
        var mine = await own.FindKeysHoldingChild(childRemoved);
        if (_replay.IsActive)
        {
            return mine;
        }

        var keys = new List<Key>(mine);
        var known = mine.Select(_tombstones.TextOf).ToHashSet(StringComparer.Ordinal);
        foreach (var key in await origin.FindKeysHoldingChild(childRemoved))
        {
            if (known.Add(_tombstones.TextOf(key)) && !await IsShadowedOrRemoved(key))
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
        Write(key, changeset, eventSequenceNumber, mode, (target, changes, writeMode) => own.ApplyChanges(target, changes, eventSequenceNumber, writeMode));

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChangesImmediately(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        Write(key, changeset, eventSequenceNumber, mode, (target, changes, writeMode) => own.ApplyChangesImmediately(target, changes, eventSequenceNumber, writeMode));

    /// <inheritdoc/>
    public async Task<SinkClaimResult> ApplyChangesWithClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, SinkWriteClaim claim, bool immediately = false)
    {
        SinkClaimResult? result = null;
        var failures = await Write(key, changeset, eventSequenceNumber, mode, async (target, changes, writeMode) =>
        {
            if (target == key && ReferenceEquals(changes, changeset))
            {
                result = await own.ApplyChangesWithClaim(target, changes, eventSequenceNumber, writeMode, claim, immediately);
                return result.WriteResult.FailedPartitions;
            }

            return immediately
                ? await own.ApplyChangesImmediately(target, changes, eventSequenceNumber, writeMode)
                : await own.ApplyChanges(target, changes, eventSequenceNumber, writeMode);
        });
        return result ?? new(SinkWriteResult.Applied(failures), SinkClaimOutcome.NotStored);
    }

    /// <inheritdoc/>
    public Task<bool> HasClaim(Key key, SinkWriteClaim claim) => own.HasClaim(key, claim);

    /// <inheritdoc/>
    public Task ReleaseClaims(IReadOnlyCollection<Key> keys, IReadOnlyCollection<SinkWriteClaim> claims) => own.ReleaseClaims(keys, claims);

    /// <inheritdoc/>
    public ValueTask<SinkEvent?> BeginEvent(ProjectionId owner, Key partition, EventSequenceNumber position, bool sharesDocuments) =>
        own.BeginEvent(owner, partition, position, sharesDocuments);

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesFor(SinkEvent sinkEvent, Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, bool immediately)
    {
        var failures = new List<FailedPartition>();
        try
        {
            await Write(
                key,
                changeset,
                eventSequenceNumber,
                mode,
                async (target, changes, writeMode) =>
                {
                    var result = await own.ApplyChangesFor(sinkEvent, target, changes, eventSequenceNumber, writeMode, immediately);
                    var failed = result.FailedPartitions.ToArray();
                    failures.AddRange(failed);

                    // Leaves the write here, as a refused removal must not be recorded as made.
                    if (result.IsRefused) throw new SinkWriteRefused(sinkEvent.Partition, sinkEvent.Position);
                    return failed;
                });
        }
        catch (SinkWriteRefused)
        {
            return SinkWriteResult.Refused(failures);
        }

        return SinkWriteResult.Applied(failures);
    }

    /// <inheritdoc/>
    public void ReturnFailures(ProjectionId? owner, IEnumerable<FailedPartition> failures) => own.ReturnFailures(owner, failures);

    /// <inheritdoc/>
    public Task BeginBulk() => own.BeginBulk();

    /// <inheritdoc/>
    public Task ResumeBulk() => own.ResumeBulk();

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk() => own.FlushBulk();

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk(ProjectionId owner) => own.FlushBulk(owner);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk() => own.EndBulk();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(CancellationToken cancellationToken) => own.EndBulk(cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner) => own.EndBulk(owner);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner, CancellationToken cancellationToken) => own.EndBulk(owner, cancellationToken);

    /// <inheritdoc/>
    /// <remarks>
    /// The replay rebuilds the rehearsal's or branch's own container, in the replay container of its own suffixed
    /// container, and the container it is moved aside to when the replay ends carries the suffix too.
    /// </remarks>
    /// <exception cref="OverlayReplayNotSupported">The read model is not built from the event log only.</exception>
    public async Task BeginReplay(ReplayContext context)
    {
        await EnsureReplayable(context);
        await _replayTombstones.Clear();
        await own.BeginReplay(OwnContext(context));
        _replay.Begin();
    }

    /// <inheritdoc/>
    /// <exception cref="OverlayReplayNotSupported">The read model is not built from the event log only.</exception>
    public async Task ResumeReplay(ReplayContext context)
    {
        await EnsureReplayable(context);
        await own.ResumeReplay(OwnContext(context));
        _replay.Begin();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Once the rebuilt container is the rehearsal's or branch's own, the removals the replay recorded join the ones it had.
    /// </remarks>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context) => EndReplayFor(context, owner: null);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context, ProjectionId owner) => EndReplayFor(context, owner);

    async Task<IEnumerable<FailedPartition>> EndReplayFor(ReplayContext context, ProjectionId? owner)
    {
        try
        {
            var ownContext = OwnContext(context);
            var failed = owner is null ? await own.EndReplay(ownContext) : await own.EndReplay(ownContext, owner);
            await _tombstones.TakeFrom(_replayTombstones);
            return failed;
        }
        finally
        {
            _replay.End();
        }
    }

    /// <inheritdoc/>
    public Task LeaveReplay() => LeaveReplayFor(owner: null);

    /// <inheritdoc/>
    public Task LeaveReplay(ProjectionId owner) => LeaveReplayFor(owner);

    async Task LeaveReplayFor(ProjectionId? owner)
    {
        try
        {
            if (owner is null) await own.LeaveReplay();
            else await own.LeaveReplay(owner);
        }
        finally
        {
            _replay.End();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// The name is the read model's, or a container a replay moved it aside to, as main names it; the rehearsal's or
    /// branch's version of it carries its suffix. Its removals only go with its own container.
    /// </remarks>
    public async Task Remove(ReadModelContainerName containerName)
    {
        var suffixed = Suffixed(containerName);
        await own.Remove(suffixed);
        if (suffixed.Value == Suffixed(_tombstones.Container).Value)
        {
            await _tombstones.Clear();
        }
    }

    /// <inheritdoc/>
    public async Task PrepareInitialRun()
    {
        await own.PrepareInitialRun();
        await _tombstones.Clear();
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

        var merged = Merge(await ReadAll(own, visibility), VisibleAtFork(await ReadAll(origin, visibility)), await _tombstones.All());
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
                var merged = Merge([.. pair.First], VisibleAtFork([.. pair.Second]), await _tombstones.All());
                return merged.Skip(skip).Take(take).ToArray().AsEnumerable();
            }))
            .Concat();
    }

    /// <summary>
    /// Find the instances of a sink a change that spans instances touches: the instances a join without a key reaches and
    /// those holding a child that is removed from all.
    /// </summary>
    /// <param name="sink">The <see cref="ISink"/> to look in.</param>
    /// <param name="change">The <see cref="Change"/>.</param>
    /// <returns>The keys and instances touched; empty for a change that only touches its own instance.</returns>
    internal static async Task<IReadOnlyList<(Key Key, ExpandoObject Instance)>> InstancesTouchedBy(ISink sink, Change change) => change switch
    {
        Joined joined when joined.Changes.Any() => await Scan(sink, joined.OnProperty, joined.Key),
        ChildRemovedFromAll childRemoved => await InstancesOf(sink, await sink.FindKeysHoldingChild(childRemoved)),
        _ => []
    };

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

    static Key? KeyOf(ExpandoObject instance) =>
        ((IDictionary<string, object?>)instance).TryGetValue("id", out var id) && id is not null
            ? new Key(id, ArrayIndexers.NoIndexers)
            : null;

    static bool Holds(object? value, IPropertyPathSegment[] path, int index, object target, Func<object, long> keptTime)
    {
        if (value is null)
        {
            return false;
        }

        if (index == path.Length)
        {
            return string.Equals(OverlayKeys.DefaultText(new Key(value, ArrayIndexers.NoIndexers)), OverlayKeys.DefaultText(new Key(target, ArrayIndexers.NoIndexers)), StringComparison.Ordinal) &&
                !TimeValues.Differ(value, target, keptTime);
        }

        return value switch
        {
            IDictionary<string, object?> properties => properties.TryGetValue(path[index].Value, out var next) && Holds(next, path, index + 1, target, keptTime),
            System.Collections.IEnumerable items and not string => items.Cast<object?>().Any(item => Holds(item, path, index, target, keptTime)),
            _ => false
        };
    }

    static async Task<IReadOnlyList<(Key Key, ExpandoObject Instance)>> InstancesOf(ISink sink, IEnumerable<Key> keys)
    {
        var instances = new List<(Key, ExpandoObject)>();
        foreach (var key in keys)
        {
            if (await sink.FindInPrimaryOrDefault(key) is { } instance)
            {
                instances.Add((key, instance));
            }
        }

        return instances;
    }

    static async Task<IReadOnlyList<(Key Key, ExpandoObject Instance)>> Scan(ISink sink, PropertyPath path, object value)
    {
        var segments = path.Segments.ToArray();
        var all = await ReadAll(sink, ReadModelInstanceVisibility.IncludeUninitialized);
        return
        [
            .. all
                .Where(instance => Holds(instance, segments, 0, value, sink.KeptTime))
                .Select(instance => (Instance: instance, Key: KeyOf(instance)))
                .Where(match => match.Key is not null)
                .Select(match => (match.Key!, match.Instance))
        ];
    }

    static bool TouchesItsOwnInstance(Change change) => change is not Joined { ArrayIndexers.IsEmpty: true, HasKeyedFrom: false };

    static Changeset<AppendedEvent, ExpandoObject> Only(AppendedEvent incoming, ExpandoObject initialState, IEnumerable<Change> changes)
    {
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(_comparer, incoming, initialState);
        foreach (var change in changes)
        {
            changeset.Add(change);
        }

        return changeset;
    }

    /// <summary>
    /// Check whether a copy of production's event is one of production's events from before the rehearsal's first own event.
    /// </summary>
    /// <param name="event">The copy.</param>
    /// <param name="originSequenceNumber">The sequence number the event has in production.</param>
    /// <returns>True when the rehearsal reads the event from production's event log, at the sequence number it has there.</returns>
    /// <remarks>
    /// A rehearsal's event log is numbered on from production's tail at its first own event, so production's earlier
    /// events have the same number in both, and every later copy comes after an event of the rehearsal and has a higher
    /// number in the rehearsal than in production. Nothing of the rehearsal comes before its first own event, so outside
    /// a replay those events never change anything.
    /// </remarks>
    static bool IsFromBeforeTheRehearsal(AppendedEvent @event, EventSequenceNumber originSequenceNumber) =>
        @event.Context.SequenceNumber == originSequenceNumber;

    static bool IsAfter(EventSequenceNumber originSequenceNumber, EventSequenceNumber? splicePoint) =>
        splicePoint is not { IsActualValue: true } || originSequenceNumber.Value > splicePoint.Value;

    static bool IsAfterFirst(EventSequenceNumber eventSequenceNumber) =>
        eventSequenceNumber.IsActualValue && eventSequenceNumber.Value > EventSequenceNumber.First.Value;

    static EventSequenceNumber WatermarkBefore(EventSequenceNumber eventSequenceNumber) =>
        IsAfterFirst(eventSequenceNumber) ? eventSequenceNumber - 1 : EventSequenceNumber.First;

    static bool IsGuardedByWatermark(SinkWriteMode mode) =>
        mode is SinkWriteMode.OnlyWhenAdvancingWatermark or SinkWriteMode.GuardedUpsert;

    /// <summary>
    /// Read an instance the rehearsal or branch does not have from the origin.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <returns>The origin's instance, or null.</returns>
    /// <remarks>
    /// When the origin's instance is newer than the fork point, the origin changed it after looking for this branch's
    /// own version and kept the old version here first, so the branch's own version is read instead.
    /// </remarks>
    async Task<ExpandoObject?> ReadThrough(Key key)
    {
        if (await _tombstones.IsRemoved(key))
        {
            return null;
        }

        var instance = await origin.FindInPrimaryOrDefault(key);
        return IsNewerThanFork(instance) ? await own.FindOrDefault(key) : instance;
    }

    string? IdOf(ExpandoObject instance) => KeyOf(instance) is { } key ? _tombstones.TextOf(key) : null;

    List<ExpandoObject> Merge(IReadOnlyList<ExpandoObject> mine, IReadOnlyList<ExpandoObject> theirs, IReadOnlySet<string> removed)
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
            else if (KeyOf(instance) is not { } key || !_tombstones.IsAmong(key, removed))
            {
                merged.Add(instance);
            }
        }

        merged.AddRange(mine.Where(instance => IdOf(instance) is not { } id || !placed.Contains(id)));
        return merged;
    }

    bool IsNewerThanFork(ExpandoObject? instance) =>
        forkPoint is { } fork && InstanceVersions.IsNewerThan(instance, fork);

    IReadOnlyList<ExpandoObject> VisibleAtFork(IReadOnlyList<ExpandoObject> instances) =>
        forkPoint is null ? instances : [.. instances.Where(instance => !IsNewerThanFork(instance))];

    async Task<bool> IsShadowedOrRemoved(Key key) =>
        await own.FindOrDefault(key) is not null || await _tombstones.IsRemoved(key);

    /// <summary>
    /// Check whether writing an instance creates it again after it was removed, so that its tombstone goes.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance about to be written.</param>
    /// <returns>True if it was removed and the rehearsal or branch does not hold it.</returns>
    /// <remarks>
    /// A tombstone does nothing for an instance the rehearsal or branch holds. It can be there for another instance
    /// whose key has the same recorded text, which must stay removed.
    /// </remarks>
    async Task<bool> IsCreatedAgain(Key key) =>
        await _tombstones.IsRemoved(key) && await own.FindOrDefault(key) is null;

    async Task EnsureReplayable(ReplayContext context)
    {
        if (isReplayable is not null && !await isReplayable())
        {
            throw new OverlayReplayNotSupported(context.ContainerName);
        }
    }

    ReplayContext OwnContext(ReplayContext context) => context with
    {
        ContainerName = Suffixed(context.ContainerName),
        RevertContainerName = Suffixed(context.RevertContainerName)
    };

    ReadModelContainerName Suffixed(ReadModelContainerName name)
    {
        var suffix = _tombstones.Suffix;
        var suffixed = suffix.Apply(string.Empty);
        return name.Value.EndsWith(suffixed, StringComparison.Ordinal) ? name : new(suffix.Apply(name.Value));
    }

    /// <summary>
    /// Write the changes of an event while the read model is being replayed: to the rehearsal's or branch's own replay
    /// container, whatever the event is, recording removals apart.
    /// </summary>
    /// <remarks>
    /// An instance created again after it was removed keeps its tombstone: the rehearsal or branch reads its own version
    /// first, so the tombstone hides nothing.
    /// </remarks>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="changeset">The changes.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/>.</param>
    /// <param name="write">Writes changes to the rehearsal's or branch's own container.</param>
    /// <returns>The failed partitions.</returns>
    async Task<IEnumerable<FailedPartition>> WriteInReplay(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        SinkWriteMode mode,
        Func<Key, IChangeset<AppendedEvent, ExpandoObject>, SinkWriteMode, Task<IEnumerable<FailedPartition>>> write)
    {
        var failed = await write(key, changeset, mode);
        if (changeset.HasBeenRemoved())
        {
            await _replayTombstones.MarkRemoved(key);
        }

        return failed;
    }

    async Task<IEnumerable<FailedPartition>> Write(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode,
        Func<Key, IChangeset<AppendedEvent, ExpandoObject>, SinkWriteMode, Task<IEnumerable<FailedPartition>>> write)
    {
        EnsureSupported(mode);
        if (_replay.IsActive)
        {
            return await WriteInReplay(key, changeset, mode, write);
        }

        if (live && BranchProvenance.MirroredFrom(changeset.Incoming.Context.Causation) is { } originSequenceNumber)
        {
            return IsFromBeforeTheRehearsal(changeset.Incoming, originSequenceNumber)
                ? []
                : await WriteFromProduction(key, changeset, originSequenceNumber, mode, write);
        }

        var changes = changeset.Changes.ToArray();
        var removed = changeset.HasBeenRemoved();
        var touchesKey = changes.Any(TouchesItsOwnInstance);
        var wasRemoved = await _tombstones.IsRemoved(key);
        var isCreatedAgain = wasRemoved && touchesKey && await own.FindOrDefault(key) is null;
        if (live && touchesKey && !wasRemoved && await own.FindOrDefault(key) is null)
        {
            await RecordTakeOver(key, changeset.Incoming, await origin.FindInPrimaryOrDefault(key));
        }

        var copied = !removed && touchesKey && !wasRemoved && await CopyOnFirstWrite(key, eventSequenceNumber);
        await CopyInstancesTouchedAcross(changes, changeset.Incoming, eventSequenceNumber);

        // A copy is recorded just before the event that caused it, except at the first position where the copy's
        // watermark would block the event itself. Bypass only the watermark guard; ExactlyOnce still needs its ledger.
        var writeMode = copied && !IsAfterFirst(eventSequenceNumber) && IsGuardedByWatermark(mode) ? SinkWriteMode.Always : mode;
        var failed = await write(key, changeset, writeMode);

        if (removed)
        {
            await _tombstones.MarkRemoved(key);
        }
        else if (isCreatedAgain)
        {
            await _tombstones.Restore(key);
        }

        return failed;
    }

    /// <summary>
    /// Write the changes of a copy of production's event in a live rehearsal.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="changeset">The changes.</param>
    /// <param name="originSequenceNumber">The sequence number the event has in production.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/>.</param>
    /// <param name="write">Writes changes to the rehearsal's own container.</param>
    /// <returns>The failed partitions.</returns>
    /// <remarks>
    /// Production already applied its event to its own instances, which the rehearsal reads through, so nothing is copied.
    /// The changes to the event's instance are written only when the rehearsal owns it and has not got the event in its
    /// copy. Changes spanning instances - joins, and removing a child from every instance holding it - reach the
    /// rehearsal's own instances only, since they are written to the rehearsal's own container.
    /// </remarks>
    async Task<IEnumerable<FailedPartition>> WriteFromProduction(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber originSequenceNumber,
        SinkWriteMode mode,
        Func<Key, IChangeset<AppendedEvent, ExpandoObject>, SinkWriteMode, Task<IEnumerable<FailedPartition>>> write)
    {
        var changes = changeset.Changes.ToArray();
        var touchesKey = changes.Any(TouchesItsOwnInstance);
        if (touchesKey && !await AppliesFromProduction(key, originSequenceNumber))
        {
            var failures = new List<FailedPartition>();
            var joins = changes.OfType<Joined>().Where(joined => !joined.HasKeyedFrom).ToArray<Change>();
            if (joins.Length > 0)
            {
                failures.AddRange(await write(key, Only(changeset.Incoming, changeset.InitialState, joins), mode));
            }

            foreach (var removal in changes.OfType<ChildRemovedFromAll>())
            {
                failures.AddRange(await RemoveFromOwnInstancesHolding(removal, changeset.Incoming, mode, write));
            }

            return failures;
        }

        var isCreatedAgain = touchesKey && await IsCreatedAgain(key);
        var failed = await write(key, changeset, mode);
        if (changeset.HasBeenRemoved())
        {
            await _tombstones.MarkRemoved(key);
        }
        else if (isCreatedAgain)
        {
            await _tombstones.Restore(key);
        }

        return failed;
    }

    /// <summary>
    /// Remove a child from every instance of the rehearsal's own holding it, for a copy of production's event.
    /// </summary>
    /// <param name="removal">The <see cref="ChildRemovedFromAll"/>.</param>
    /// <param name="incoming">The copy of production's event.</param>
    /// <param name="mode">The <see cref="SinkWriteMode"/>.</param>
    /// <param name="write">Writes changes to the rehearsal's own container.</param>
    /// <returns>The failed partitions.</returns>
    /// <remarks>
    /// The removal spans the container it is written to, so it is written once, for one of the rehearsal's own instances
    /// holding the child, on top of that instance's own state.
    /// </remarks>
    async Task<IEnumerable<FailedPartition>> RemoveFromOwnInstancesHolding(
        ChildRemovedFromAll removal,
        AppendedEvent incoming,
        SinkWriteMode mode,
        Func<Key, IChangeset<AppendedEvent, ExpandoObject>, SinkWriteMode, Task<IEnumerable<FailedPartition>>> write)
    {
        foreach (var holder in await own.FindKeysHoldingChild(removal))
        {
            if (await own.FindOrDefault(holder) is { } state)
            {
                return await write(holder, Only(incoming, state.Clone(), [removal]), mode);
            }
        }

        return [];
    }

    async Task<bool> CopyOnFirstWrite(Key key, EventSequenceNumber eventSequenceNumber)
    {
        if (await own.FindOrDefault(key) is not null)
        {
            return false;
        }

        var instance = await origin.FindInPrimaryOrDefault(key);
        if (instance is null || IsNewerThanFork(instance))
        {
            return false;
        }

        await CopyFromOrigin(key, instance, eventSequenceNumber);
        return true;
    }

    async Task CopyInstancesTouchedAcross(IEnumerable<Change> changes, AppendedEvent cause, EventSequenceNumber eventSequenceNumber)
    {
        foreach (var change in changes)
        {
            foreach (var (key, instance) in await InstancesTouchedBy(origin, change))
            {
                if (!await IsShadowedOrRemoved(key) && !IsNewerThanFork(instance))
                {
                    await RecordTakeOver(key, cause, instance);
                    await CopyFromOrigin(key, instance, eventSequenceNumber);
                }
            }
        }
    }

    /// <summary>
    /// Copy an instance from the origin, just before the event of the rehearsal or branch that changes it.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="instance">The origin's instance.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event about to change it.</param>
    /// <returns>The <see cref="IsolatedReplaceResult"/>.</returns>
    Task<IsolatedReplaceResult> CopyFromOrigin(Key key, ExpandoObject instance, EventSequenceNumber eventSequenceNumber) =>
        own.ReplaceIsolated(key, Copyable(instance), WatermarkBefore(eventSequenceNumber));

    /// <summary>
    /// Record where a live rehearsal takes an instance over from production: its splice point.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> of the instance.</param>
    /// <param name="cause">The event of the rehearsal taking it over.</param>
    /// <param name="originInstance">Production's instance, or null when production does not have it.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// Production's observer has handled every event up to the cause's watermark before the cause is handled, so the
    /// copy holds at least those, and their copies all come before the cause in the rehearsal's event log. When the
    /// copy also holds later ones, production's observer was ahead. The splice point is the later of the two: the
    /// watermark, or the last of production's events the copy holds. Copies of production's events up to it are never
    /// applied to the instance, however often they are delivered; the ones after it are. The order for the instance is
    /// production up to the splice point, then the rehearsal's event log after it. It is recorded before the copy:
    /// without the copy it decides nothing, and a copy is never left without it.
    /// </remarks>
    async Task RecordTakeOver(Key key, AppendedEvent cause, ExpandoObject? originInstance)
    {
        if (!live || BranchProvenance.WatermarkOf(cause.Context.Causation) is not { } watermark)
        {
            return;
        }

        var splicePoint = InstanceVersions.LastUpdated(originInstance) is { IsActualValue: true } lastUpdated && IsAfter(lastUpdated, watermark)
            ? lastUpdated
            : watermark;
        await _tombstones.RecordSplicePoint(key, splicePoint);
    }
}
