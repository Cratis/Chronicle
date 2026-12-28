// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Represents an <see cref="ISink"/> of an origin branches fork from - main or a rehearsal - that keeps the version an
/// open branch must see before it changes an instance after the branch's fork point.
/// </summary>
/// <param name="inner">The <see cref="ISink"/> of the origin.</param>
/// <param name="eventStore">The <see cref="EventStoreName"/> the origin belongs to.</param>
/// <param name="origin">The <see cref="EventStoreNamespaceName"/> of the origin.</param>
/// <param name="snapshots">The <see cref="ISnapshotBranches"/> telling which branches forked before an event.</param>
/// <param name="overlays">Gets the <see cref="OverlaySink"/> of the read model in a rehearsal or branch.</param>
/// <remarks>
/// <para>
/// A branch sees its origin as it was at the fork point. Before a change caused by an event after a branch's fork point
/// is written, every instance the change touches is handed to the branch as it is now, unless the branch already has its
/// own version - so a branch gets at most one copy of an instance, and an instance it never looks at costs nothing more.
/// An instance the origin does not have yet is recorded as absent in the branch, so it does not appear there.
/// </para>
/// <para>
/// A branch of a rehearsal sees main through the rehearsal: main keeps the version for it only where the rehearsal does
/// not have its own version of the instance, and the rehearsal keeps the version for it when the rehearsal changes one.
/// </para>
/// <para>
/// When the origin's instance carries the sequence number of the event that last updated it, an instance last updated
/// after a branch's fork point already had its version kept, so the branch is not looked at again.
/// </para>
/// </remarks>
public class SnapshotSink(
    ISink inner,
    EventStoreName eventStore,
    EventStoreNamespaceName origin,
    ISnapshotBranches snapshots,
    Func<BranchScope, Task<OverlaySink>> overlays) : ISink
{
    readonly bool _originIsMain = !BranchScope.IsScoped(origin);

    /// <summary>
    /// Gets the <see cref="ISink"/> this keeps the versions of branches for.
    /// </summary>
    public ISink Inner => inner;

    /// <inheritdoc/>
    public SinkTypeId TypeId => inner.TypeId;

    /// <inheritdoc/>
    public bool KeepsTimeOfDayAsText => inner.KeepsTimeOfDayAsText;

    /// <inheritdoc/>
    public bool SupportsIsolatedReplace => inner.SupportsIsolatedReplace;

    /// <inheritdoc/>
    public bool IsInBulkMode => inner.IsInBulkMode;

    /// <inheritdoc/>
    public Task<bool> CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite write) => inner.CanGuaranteeExactlyOnceWrites(write);

    /// <inheritdoc/>
    public Task ClearAppliedPartition(Key partition, ProjectionSinkWriter writer) => inner.ClearAppliedPartition(partition, writer);

    /// <inheritdoc/>
    public long KeptTime(object time) => inner.KeptTime(time);

    /// <inheritdoc/>
    public Task EnsureProvenance() => inner.EnsureProvenance();

    /// <inheritdoc/>
    public Task<IsolatedReplaceResult> ReplaceIsolated(Key key, ExpandoObject? state, EventSequenceNumber watermark) =>
        inner.ReplaceIsolated(key, state, watermark);

    /// <inheritdoc/>
    public Task<LastHandledPosition> GetLastHandledPosition(Key key) => inner.GetLastHandledPosition(key);

    /// <inheritdoc/>
    public Task<ExpandoObject?> FindOrDefault(Key key) => inner.FindOrDefault(key);

    /// <inheritdoc/>
    public Task<ExpandoObject?> FindOrDefault(Key key, SinkWriteMode mode) => inner.FindOrDefault(key, mode);

    /// <inheritdoc/>
    public Task<ExpandoObject?> FindInPrimaryOrDefault(Key key) => inner.FindInPrimaryOrDefault(key);

    /// <inheritdoc/>
    public Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue) =>
        inner.TryFindRootKeyByChildValue(childPropertyPath, childValue);

    /// <inheritdoc/>
    public Task<bool> HasJoinMatch(PropertyPath joinOnProperty, object joinValue) =>
        inner.HasJoinMatch(joinOnProperty, joinValue);

    /// <inheritdoc/>
    public Task<bool> WouldMatchJoin(PropertyPath joinOnProperty, object joinValue, Key key, ExpandoObject instance) =>
        inner.WouldMatchJoin(joinOnProperty, joinValue, key, instance);

    /// <inheritdoc/>
    public Task<Option<Key>> TryFindRootKeyByChildValueInRoot(PropertyPath childPropertyPath, object childValue, Key rootKey) =>
        inner.TryFindRootKeyByChildValueInRoot(childPropertyPath, childValue, rootKey);

    /// <inheritdoc/>
    public Task<IReadOnlyCollection<Key>> FindKeysHoldingChild(ChildRemovedFromAll childRemoved) => inner.FindKeysHoldingChild(childRemoved);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber) =>
        ApplyChanges(key, changeset, eventSequenceNumber, SinkWriteMode.Always);

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> ApplyChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        await PreserveForBranches(key, changeset, eventSequenceNumber, mode);
        return await inner.ApplyChanges(key, changeset, eventSequenceNumber, mode);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> ApplyChangesImmediately(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        await PreserveForBranches(key, changeset, eventSequenceNumber, mode);
        return await inner.ApplyChangesImmediately(key, changeset, eventSequenceNumber, mode);
    }

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        if (mode != SinkWriteMode.ExactlyOnceRootJoins)
        {
            return SinkWriteResult.Applied(await ApplyChanges(key, changeset, eventSequenceNumber, mode));
        }

        // Preserving fork-point copies does not split the write to the origin: forward the entire cycle and its outcome.
        await PreserveForBranches(key, changeset, eventSequenceNumber, mode);
        return await inner.ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);
    }

    /// <inheritdoc/>
    public async Task<SinkClaimResult> ApplyChangesWithClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, SinkWriteClaim claim, bool immediately = false)
    {
        await PreserveForBranches(key, changeset, eventSequenceNumber, mode);
        return await inner.ApplyChangesWithClaim(key, changeset, eventSequenceNumber, mode, claim, immediately);
    }

    /// <inheritdoc/>
    public Task<bool> HasClaim(Key key, SinkWriteClaim claim) => inner.HasClaim(key, claim);

    /// <inheritdoc/>
    public Task ReleaseClaims(IReadOnlyCollection<Key> keys, IReadOnlyCollection<SinkWriteClaim> claims) => inner.ReleaseClaims(keys, claims);

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesImmediatelyWithResult(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        if (mode != SinkWriteMode.ExactlyOnceRootJoins)
        {
            return SinkWriteResult.Applied(await ApplyChangesImmediately(key, changeset, eventSequenceNumber, mode));
        }

        await PreserveForBranches(key, changeset, eventSequenceNumber, mode);
        return await inner.ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode);
    }

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyRootJoinChanges(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, ProjectionSinkWriter writer)
    {
        // Preserving fork-point copies does not split the write to the origin: forward the entire cycle and its outcome.
        await PreserveForBranches(key, changeset, eventSequenceNumber, SinkWriteMode.ExactlyOnceRootJoins);
        return await inner.ApplyRootJoinChanges(key, changeset, eventSequenceNumber, writer);
    }

    /// <inheritdoc/>
    public ValueTask<SinkEvent?> BeginEvent(ProjectionId owner, Key partition, EventSequenceNumber position, bool sharesDocuments) =>
        inner.BeginEvent(owner, partition, position, sharesDocuments);

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesFor(SinkEvent sinkEvent, Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode, bool immediately)
    {
        await PreserveForBranches(key, changeset, eventSequenceNumber, mode);
        var result = await inner.ApplyChangesFor(sinkEvent, key, changeset, eventSequenceNumber, mode, immediately);

        // Only the root-join cycle reports a superseded write through this sink; a refusal must always reach the caller.
        return mode == SinkWriteMode.ExactlyOnceRootJoins ? result : result with { IsSuperseded = false };
    }

    /// <inheritdoc/>
    public void ReturnFailures(ProjectionId? owner, IEnumerable<FailedPartition> failures) => inner.ReturnFailures(owner, failures);

    /// <inheritdoc/>
    public Task BeginBulk() => inner.BeginBulk();

    /// <inheritdoc/>
    public Task ResumeBulk() => inner.ResumeBulk();

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk() => inner.FlushBulk();

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk(ProjectionId owner) => inner.FlushBulk(owner);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk() => inner.EndBulk();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(CancellationToken cancellationToken) => inner.EndBulk(cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner) => inner.EndBulk(owner);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner, CancellationToken cancellationToken) => inner.EndBulk(owner, cancellationToken);

    /// <inheritdoc/>
    public Task BeginReplay(ReplayContext context) => inner.BeginReplay(context);

    /// <inheritdoc/>
    public Task ResumeReplay(ReplayContext context) => inner.ResumeReplay(context);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context) => inner.EndReplay(context);

    /// <inheritdoc/>
    public Task LeaveReplay() => inner.LeaveReplay();

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context, ProjectionId owner) => inner.EndReplay(context, owner);

    /// <inheritdoc/>
    public Task LeaveReplay(ProjectionId owner) => inner.LeaveReplay(owner);

    /// <inheritdoc/>
    public Task Remove(ReadModelContainerName containerName) => inner.Remove(containerName);

    /// <inheritdoc/>
    public Task PrepareInitialRun() => inner.PrepareInitialRun();

    /// <inheritdoc/>
    public Task EnsureIndexes() => inner.EnsureIndexes();

    /// <inheritdoc/>
    public Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        inner.GetInstances(occurrence, skip, take);

    /// <inheritdoc/>
    public Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility) =>
        inner.GetInstances(occurrence, skip, take, visibility);

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        inner.ObserveInstances(occurrence, skip, take);

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility) =>
        inner.ObserveInstances(occurrence, skip, take, visibility);

    async Task PreserveForBranches(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        // A globally scoped instance is shared by every namespace; rehearsals and branches keep no copies of it.
        if (mode == SinkWriteMode.FencedGlobal)
        {
            return;
        }

        var branches = await snapshots.ForkedBefore(eventStore, origin, eventSequenceNumber);
        if (branches.Count == 0)
        {
            return;
        }

        var touched = await Touched(key, changeset);
        foreach (var branch in branches)
        {
            await Preserve(branch, touched);
        }
    }

    async Task<IReadOnlyList<(Key Key, ExpandoObject? Version)>> Touched(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset)
    {
        var changes = changeset.Changes.ToArray();
        var touched = new List<(Key, ExpandoObject?)>();
        var known = new HashSet<string>(StringComparer.Ordinal);
        var touchesKey = !changes.All(change => change is Joined { ArrayIndexers.IsEmpty: true, HasKeyedFrom: false });
        if (touchesKey)
        {
            touched.Add((key, await inner.FindOrDefault(key)));
            known.Add(OverlayKeys.Canonical(key, inner));
        }

        foreach (var change in changes)
        {
            foreach (var (other, version) in await OverlaySink.InstancesTouchedBy(inner, change))
            {
                if (known.Add(OverlayKeys.Canonical(other, inner)))
                {
                    touched.Add((other, version));
                }
            }
        }

        return touched;
    }

    async Task Preserve(BranchForkPoint branch, IReadOnlyList<(Key Key, ExpandoObject? Version)> touched)
    {
        var target = await overlays(branch.Scope);
        var rehearsal = branch.ThroughRehearsal && branch.Scope.OriginScope is { } originScope
            ? await overlays(originScope)
            : null;

        foreach (var (key, version) in touched)
        {
            // The instance was last updated after the fork point, so the version the branch sees was kept then.
            if (_originIsMain && version is not null && InstanceVersions.IsNewerThan(version, branch.ForkPoint))
            {
                continue;
            }

            if (rehearsal is not null && await rehearsal.Shadows(key))
            {
                continue;
            }

            await target.Preserve(key, version);
        }
    }
}
