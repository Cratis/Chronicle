// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Occurrences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchMerger"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for the branch catalog, storage cleanup and the event sequences merged into.</param>
/// <param name="storage">The <see cref="IStorage"/> holding the events of the rehearsal or branch.</param>
/// <param name="metadataManager">The <see cref="IJsonSchemaMetadataManager"/> releasing personal data before it is appended again.</param>
/// <param name="converter">The <see cref="IExpandoObjectConverter"/>.</param>
/// <param name="schemaCache">The <see cref="IEventTypeSchemaCache"/>.</param>
/// <param name="logger">The <see cref="ILogger"/> for logging.</param>
/// <param name="clock">Optional <see cref="TimeProvider"/>; defaults to <see cref="TimeProvider.System"/>.</param>
/// <remarks>
/// <para>
/// Merging appends the events of the rehearsal or branch to its origin - main, or the rehearsal a branch was started
/// from - and never changes events already there. Each merged event records where it came from, and each is appended
/// with an idempotency key derived from it, so a merge that fails part way can be repeated without duplicating events.
/// </para>
/// <para>
/// An event source conflicts when the origin got events for it that the rehearsal or branch did not see: events after
/// the watermark its events recorded, other than events merged from the same rehearsal or branch. A conflict rejects
/// the whole merge; the check is repeated at append time through the concurrency of the origin, so a change between the
/// check and the append is rejected too.
/// </para>
/// <para>
/// The source is fenced against writes and its outstanding appends are drained before reading its events. Recording
/// the merge renews the fence for 30 minutes so cleanup can delete the source's events, observers, and read models.
/// A rehearsal can accept new writes during cleanup if cleanup outlasts that window or the catalog activation.
/// </para>
/// </remarks>
public class BranchMerger(
    IGrainFactory grainFactory,
    IStorage storage,
    IJsonSchemaMetadataManager metadataManager,
    IExpandoObjectConverter converter,
    IEventTypeSchemaCache schemaCache,
    ILogger<BranchMerger> logger,
    TimeProvider? clock = null) : IBranchMerger
{
    /// <summary>
    /// The number of events appended to the origin at a time.
    /// </summary>
    internal const int BatchSize = 500;

    const int MaxDrainRounds = 3;
    const int MaxBatchAttempts = 3;

    static readonly TimeSpan _proofWindow = TimeSpan.FromMinutes(4);
    static readonly TimeSpan _renewEvery = TimeSpan.FromSeconds(100);
    static readonly TimeSpan _catalogWorkWindow = BranchCatalog.MergeFenceLifetime - TimeSpan.FromMinutes(5);

    readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <inheritdoc/>
    public async Task<int> Merge(EventStoreName eventStore, BranchScope scope, IEnumerable<EventSequenceNumber> selection)
    {
        var key = new BranchCatalogKey(eventStore, scope.Namespace);
        var catalog = grainFactory.GetGrain<IBranchCatalog>(key);
        var fence = await catalog.BeginMerge(scope);
        var catalogLeaseStart = _clock.GetTimestamp();
        try
        {
            var branch = await catalog.Find(scope) ?? throw new BranchNotFoundForScope(scope);
            BranchLifecycle.EnsureMergeable(branch, _clock.GetUtcNow());

            var merged = await MergeEvents(eventStore, new(scope, branch, fence, CheckCatalogFence), selection);
            await catalog.RecordMerge(scope, merged, fence.Token);
            try
            {
                await grainFactory.GetGrain<IBranchStorageCleanup>(key).Remove(scope);
            }
            catch (BranchStorageRemovalFailed exception)
            {
                logger.MergedButStorageRemovalFailed(exception, scope.ScopedNamespace.Value);
            }

            return merged;
        }
        finally
        {
            try
            {
                await catalog.ReleaseMerge(scope, fence.Token);
            }
            catch (Exception exception)
            {
                logger.FailedReleasingMergeFence(exception, scope.ScopedNamespace.Value);
            }
        }

        void CheckCatalogFence()
        {
            if (_clock.GetElapsedTime(catalogLeaseStart) > _catalogWorkWindow)
            {
                throw new BranchMergeFenceLost(scope);
            }
        }
    }

    static async Task<IReadOnlyCollection<EventSequenceId>> ListSourceSequences(IEventStoreNamespaceStorage source)
    {
        var sequences = await source.GetEventSequences();
        return [.. sequences.Where(id => id != EventSequenceId.System && BranchRules.IsBranched(id)).OrderBy(id => id.IsEventLog ? 0 : 1)];
    }

    /// <summary>
    /// Get the first event a rehearsal or branch appended itself. The event log of a branch reads its origin up to the
    /// fork point before its own events, which are numbered after it; the event log of a rehearsal reads production's
    /// event log up to its first own event.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/> being merged.</param>
    /// <param name="sequenceId">The <see cref="EventSequenceId"/> being merged.</param>
    /// <param name="sequence">The <see cref="IEventSequenceStorage"/> of the event sequence being merged.</param>
    /// <returns>The <see cref="EventSequenceNumber"/> to read from.</returns>
    static async Task<EventSequenceNumber> FirstOwnEvent(BranchDescriptor branch, EventSequenceId sequenceId, IEventSequenceStorage sequence)
    {
        if (!branch.IsRehearsal && sequenceId.IsEventLog && branch.ForkPoint.IsActualValue)
        {
            return branch.ForkPoint.Next();
        }

        return sequence is IBranchEventSequenceStorage composed && await composed.GetForkPoint() is { IsActualValue: true } readUpTo
            ? readUpTo.Next()
            : EventSequenceNumber.First;
    }

    static async Task<List<AppendedEvent>> ReadSelectedEvents(
        FencedBranch branch,
        EventSequenceId sequenceId,
        IEventSequenceStorage sequence,
        HashSet<ulong> selected)
    {
        branch.CheckCatalogFence();
        var from = await FirstOwnEvent(branch.Descriptor, sequenceId, sequence);
        var appliedSelection = sequenceId.IsEventLog ? selected : [];
        var events = await Read(sequence, from, appliedSelection, branch.CheckCatalogFence);
        if (appliedSelection.Count > 0)
        {
            EnsureSelectionExists(branch.Scope, appliedSelection, events);
        }

        return events;
    }

    static async Task<List<AppendedEvent>> Read(IEventSequenceStorage sequence, EventSequenceNumber from, HashSet<ulong> selected, Action checkCatalogFence)
    {
        var events = new List<AppendedEvent>();
        checkCatalogFence();
        using var cursor = await sequence.GetFromSequenceNumber(from);
        while (true)
        {
            checkCatalogFence();
            if (!await cursor.MoveNext()) break;

            // A rehearsal's copies of production's events are production's already; only its own events are merged.
            events.AddRange(cursor.Current.Where(@event =>
                !BranchProvenance.IsMirrored(@event.Context.Causation) &&
                (selected.Count == 0 || selected.Contains(@event.Context.SequenceNumber.Value))));
        }

        return events;
    }

    static void EnsureSelectionExists(BranchScope scope, HashSet<ulong> selected, IEnumerable<AppendedEvent> events)
    {
        var missing = selected.Except(events.Select(_ => _.Context.SequenceNumber.Value)).Order().ToArray();
        if (missing.Length > 0)
        {
            throw new BranchMergeSelectionNotFound(scope, missing.Select(_ => new EventSequenceNumber(_)));
        }
    }

    static async Task EnsureNoEffectReceiptsWouldBeDropped(BranchScope scope, IEventStoreNamespaceStorage source, IReadOnlyCollection<SequenceMerge> plans)
    {
        if (plans.Count == 0 || source.GetEventSequence(EventSequenceId.Log) is not IEffectReceiptStorage receipts)
        {
            return;
        }

        var selected = plans.ToDictionary(plan => plan.EventSequenceId, plan => plan.Events.Select(@event => @event.Context.SequenceNumber.Value).Order().ToArray());
        bool covered;
        try
        {
            covered = await receipts.HasAppendedEffectReceiptCovering(selected);
        }
        catch (OccurrencesStorageNotSupported exception)
        {
            throw new BranchMergeWouldDropEffectReceipts(scope, exception);
        }

        if (covered)
        {
            throw new BranchMergeWouldDropEffectReceipts(scope);
        }
    }

    static async Task<OriginCheck> CheckOrigin(
        FencedBranch branch,
        SequenceMerge plan,
        IEventSequenceStorage origin,
        Func<bool, Task> ensureLeases)
    {
        var conflicts = new List<EventSourceId>();
        var expectations = new Dictionary<EventSourceId, EventSequenceNumber>();
        var fallback = !branch.Descriptor.IsRehearsal && plan.EventSequenceId.IsEventLog && branch.Descriptor.ForkPoint.IsActualValue
            ? branch.Descriptor.ForkPoint
            : EventSequenceNumber.BeforeFirst;
        foreach (var bySource in plan.Events.GroupBy(_ => _.Context.EventSourceId))
        {
            var watermark = bySource
                .Select(_ => BranchProvenance.WatermarkOf(_.Context.Causation) ?? fallback)
                .MinBy(_ => _.IsBeforeFirst ? 0UL : _.Value + 1)!;

            var tail = EventSequenceNumber.BeforeFirst;
            await ensureLeases(false);
            using var cursor = await origin.GetFromSequenceNumber(watermark.IsBeforeFirst ? EventSequenceNumber.First : watermark.Next(), bySource.Key);
            while (await MoveNextWithRenewal(cursor))
            {
                foreach (var @event in cursor.Current)
                {
                    tail = @event.Context.SequenceNumber;
                    if (BranchProvenance.MergedFrom(@event.Context.Causation) != branch.Scope.ScopedNamespace && !conflicts.Contains(bySource.Key))
                    {
                        conflicts.Add(bySource.Key);
                    }
                }
            }

            expectations[bySource.Key] = tail.IsBeforeFirst ? watermark : tail;
        }

        return new(conflicts, expectations);

        async Task<bool> MoveNextWithRenewal(IEventCursor cursor)
        {
            await ensureLeases(true);
            return await cursor.MoveNext();
        }
    }

    static void AdvanceExpectedTails(
        Dictionary<EventSourceId, EventSequenceNumber> expected,
        IEnumerable<AppendedEvent> batch,
        IEnumerable<EventSequenceNumber> sequenceNumbers)
    {
        // Keyed replays return their original sequence numbers, so never move the expected tail backward.
        foreach (var (@event, sequenceNumber) in batch.Zip(sequenceNumbers))
        {
            var source = @event.Context.EventSourceId;
            var tail = expected[source];
            if (tail.IsBeforeFirst || sequenceNumber > tail)
            {
                expected[source] = sequenceNumber;
            }
        }
    }

    static ConcurrencyScope Expect(EventSequenceNumber tail) => new(tail, true, null, null, null, null);

    static async Task<IdempotentAppendManyResult> AppendBatch(
        FencedBranch branch,
        SequenceMerge plan,
        IReadOnlyCollection<EventToAppend> events,
        IReadOnlyList<IdempotencyKey?> keys,
        ConcurrencyScopes scopes,
        Func<Task> beforeAppend)
    {
        var correlationId = CorrelationId.New();
        for (var attempt = 1; ; attempt++)
        {
            await beforeAppend();
            var result = await plan.OriginSequence.AppendMergeBatch(branch.Fence.Token, events, keys, correlationId, [], Identity.System, scopes);
            if (result.IsSuccess) return result;

            if (result.Result.Errors.Contains(AppendError.MergeFenceLost))
            {
                throw new BranchMergeOriginFenceLost(branch.Scope, plan.EventSequenceId);
            }

            if (attempt == MaxBatchAttempts || !CanRetry(result))
            {
                throw new BranchMergeAppendFailed(branch.Scope, plan.EventSequenceId, result);
            }
        }
    }

    static bool CanRetry(IdempotentAppendManyResult result) =>
        !result.Conflicts.Any() && !result.Result.HasConstraintViolations && !result.Result.HasConcurrencyViolations &&
        result.Result.HasErrors && result.Result.Errors.All(error =>
            error == AppendError.AppendOutcomeUnknown || error == AppendError.ConstraintIndexUnavailable || error == AppendError.SequenceNumberCollisionsPersisted);

    static async Task RenewValidatedOriginFence(FencedBranch branch, SequenceMerge plan)
    {
        // Old silos run MayAppendAsync (including EnsureIndexes on a custom origin). Only do this after validation.
        IdempotentAppendManyResult result;
        try
        {
            result = await plan.OriginSequence.AppendMergeBatch(branch.Fence.Token, [], [], CorrelationId.New(), [], Identity.System, new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope>()));
        }
        catch (Exception)
        {
            throw new BranchMergeOriginFenceLost(branch.Scope, plan.EventSequenceId);
        }

        if (!result.IsSuccess)
        {
            throw new BranchMergeOriginFenceLost(branch.Scope, plan.EventSequenceId);
        }
    }

    static async Task RenewBeforeValidation(FencedBranch branch, OriginFence fence)
    {
        var held = await fence.Plan.OriginSequence.FenceForMerge(branch.Fence.Token, fence.Sources);
        if (held.Count > 0)
        {
            throw new BranchMergeOriginLeaseUnproven(branch.Scope, fence.Plan.EventSequenceId);
        }
    }

    async Task FenceOrigins(FencedBranch branch, IReadOnlyCollection<SequenceMerge> plans, List<OriginFence> acquired, Func<bool, Task> ensureLeases)
    {
        foreach (var plan in plans)
        {
            await ensureLeases(false);
            var sources = plan.Events.Select(@event => @event.Context.EventSourceId).Distinct().ToArray();

            // A call that times out may still have acquired the fence. Release by token in that case too.
            var fence = new OriginFence(plan, sources, _clock.GetTimestamp());
            acquired.Add(fence);
            var held = await plan.OriginSequence.FenceForMerge(branch.Fence.Token, sources);
            if (held.Count > 0)
            {
                acquired.RemoveAt(acquired.Count - 1);
                throw new BranchMergeOriginBusy(branch.Scope, plan.EventSequenceId, held);
            }
        }
    }

    void CheckOriginProof(FencedBranch branch, OriginFence fence)
    {
        // An old or reactivated receiver can re-take a lapsed token, so success does not prove continuity.
        if (_clock.GetElapsedTime(fence.RenewalStarted) >= _proofWindow)
        {
            throw new BranchMergeOriginLeaseUnproven(branch.Scope, fence.Plan.EventSequenceId);
        }
    }

    async Task<int> MergeEvents(
        EventStoreName eventStore,
        FencedBranch branch,
        IEnumerable<EventSequenceNumber> selection)
    {
        var scope = branch.Scope;
        var selected = selection.Select(_ => _.Value).ToHashSet();
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var source = eventStoreStorage.GetNamespace(scope.ScopedNamespace);
        var target = eventStoreStorage.GetNamespace(scope.OriginNamespace);
        branch.CheckCatalogFence();
        var sourceSequences = await DrainSource(eventStore, scope, source, branch.Fence.ConfirmedSequences);
        branch.CheckCatalogFence();
        var sequences = selected.Count > 0 ? [EventSequenceId.Log] : sourceSequences;

        var plans = new List<SequenceMerge>();
        foreach (var sequenceId in sequences)
        {
            var sequence = source.GetEventSequence(sequenceId);
            var events = await ReadSelectedEvents(branch, sequenceId, sequence, selected);

            if (events.Count > 0)
            {
                plans.Add(new(sequenceId, grainFactory.GetEventSequence(sequenceId, eventStore, scope.OriginNamespace), events));
            }
        }

        await EnsureNoEffectReceiptsWouldBeDropped(scope, source, plans);

        var acquired = new List<OriginFence>();
        var validated = false;
        try
        {
            await FenceOrigins(branch, plans, acquired, EnsureOriginLeases);

            var checkedPlans = new List<(SequenceMerge Plan, OriginCheck Check)>();
            foreach (var plan in plans)
            {
                checkedPlans.Add((plan, await CheckOrigin(branch, plan, target.GetEventSequence(plan.EventSequenceId), EnsureOriginLeases)));
            }

            var conflicts = checkedPlans.SelectMany(entry => entry.Check.Conflicts.Select(eventSourceId => new BranchMergeConflict(entry.Plan.EventSequenceId, eventSourceId))).ToArray();
            if (conflicts.Length > 0)
            {
                throw new BranchMergeConflicts(scope, conflicts);
            }

            validated = true;
            var content = new StoredConstraintEventContent(eventStore, scope.ScopedNamespace, eventStoreStorage.EventTypes, metadataManager, converter, schemaCache);
            foreach (var (plan, check) in checkedPlans)
            {
                await Append(eventStore, branch, plan, check.Expectations, content, EnsureOriginLeases);
            }

            return plans.Sum(plan => plan.Events.Count);
        }
        finally
        {
            await ReleaseOriginFences(branch, acquired);
        }

        async Task EnsureOriginLeases(bool forceRenewal)
        {
            CheckLeases();
            foreach (var fence in acquired)
            {
                if (forceRenewal || _clock.GetElapsedTime(fence.RenewalStarted) >= _renewEvery)
                {
                    var started = _clock.GetTimestamp();
                    if (validated)
                    {
                        await RenewValidatedOriginFence(branch, fence.Plan);
                    }
                    else
                    {
                        await RenewBeforeValidation(branch, fence);
                    }

                    CheckLeases();
                    fence.RenewalStarted = started;
                }
            }

            CheckLeases();
        }

        void CheckLeases()
        {
            branch.CheckCatalogFence();
            foreach (var fence in acquired) CheckOriginProof(branch, fence);
        }
    }

    async Task ReleaseOriginFences(FencedBranch branch, IReadOnlyCollection<OriginFence> acquired)
    {
        foreach (var fence in acquired)
        {
            try
            {
                await fence.Plan.OriginSequence.ReleaseMergeFence(branch.Fence.Token);
            }
            catch (Exception exception)
            {
                logger.FailedReleasingOriginMergeFence(exception, branch.Scope.ScopedNamespace.Value, fence.Plan.EventSequenceId.Value);
            }
        }
    }

    async Task<IReadOnlyCollection<EventSequenceId>> DrainSource(
        EventStoreName eventStore,
        BranchScope scope,
        IEventStoreNamespaceStorage source,
        ImmutableArray<EventSequenceId> confirmedSequences)
    {
        var sequences = await ListSourceSequences(source);
        var pending = sequences.Concat(confirmedSequences).ToHashSet();
        var drained = new HashSet<EventSequenceId>();
        for (var round = 0; round < MaxDrainRounds; round++)
        {
            foreach (var sequence in pending)
            {
                await grainFactory.GetEventSequence(sequence, eventStore, scope.ScopedNamespace).DrainAppends();
            }

            drained.UnionWith(pending);
            sequences = await ListSourceSequences(source);
            pending = sequences.Except(drained).ToHashSet();
            if (pending.Count == 0)
            {
                return sequences;
            }
        }

        throw new BranchMergeDrainDidNotStabilize(scope);
    }

    async Task Append(
        EventStoreName eventStore,
        FencedBranch branch,
        SequenceMerge plan,
        IReadOnlyDictionary<EventSourceId, EventSequenceNumber> expectations,
        StoredConstraintEventContent content,
        Func<bool, Task> ensureLeases)
    {
        var scope = branch.Scope;
        var schemas = storage.GetEventStore(eventStore).EventTypes;
        var expected = new Dictionary<EventSourceId, EventSequenceNumber>(expectations);
        var firstBatch = true;
        foreach (var batch in plan.Events.Chunk(BatchSize))
        {
            var events = new List<EventToAppend>();
            var keys = new List<IdempotencyKey?>();

            // Check even sources in later batches before writing anything to this sequence.
            var scopes = firstBatch ? expected.ToDictionary(entry => entry.Key, entry => Expect(entry.Value)) : [];
            foreach (var @event in batch)
            {
                await ensureLeases(false);
                var context = @event.Context;
                if (!scopes.ContainsKey(context.EventSourceId))
                {
                    scopes[context.EventSourceId] = Expect(expected[context.EventSourceId]);
                }

                var (released, _) = await content.Release(@event);
                var schema = await schemas.FindStoredSchemaFor(context.EventType);
                events.Add(new EventToAppend(
                    context.EventSourceType,
                    context.EventSourceId,
                    context.EventStreamType,
                    context.EventStreamId,
                    context.EventType,
                    context.Tags,
                    converter.ToJsonObject(released, schema ?? new JsonSchema()),
                    context.Occurred,
                    context.SubjectIsEventSourceId ? null : context.Subject)
                {
                    NamedTags = [.. context.NamedTags],
                    Causation =
                    [
                        .. context.Causation.Where(_ => _.Type != BranchProvenance.Watermark),
                        BranchProvenance.ForMerge(scope, plan.EventSequenceId, context.SequenceNumber, _clock.GetUtcNow())
                    ]
                });
                keys.Add(new IdempotencyKey($"merge:{scope.ScopedNamespace}:{plan.EventSequenceId}:{context.SequenceNumber.Value}"));
            }

            var result = await AppendBatch(branch, plan, events, keys, new ConcurrencyScopes(scopes), () => ensureLeases(true));
            AdvanceExpectedTails(expected, batch, result.Result.SequenceNumbers);
            firstBatch = false;
        }
    }

    sealed record FencedBranch(BranchScope Scope, BranchDescriptor Descriptor, BranchMergeFence Fence, Action CheckCatalogFence);

    sealed class OriginFence(SequenceMerge plan, IReadOnlyCollection<EventSourceId> sources, long renewalStarted)
    {
        public SequenceMerge Plan { get; } = plan;

        public IReadOnlyCollection<EventSourceId> Sources { get; } = sources;

        public long RenewalStarted { get; set; } = renewalStarted;
    }

    sealed record SequenceMerge(EventSequenceId EventSequenceId, IEventSequence OriginSequence, IReadOnlyCollection<AppendedEvent> Events);

    sealed record OriginCheck(IReadOnlyCollection<EventSourceId> Conflicts, IReadOnlyDictionary<EventSourceId, EventSequenceNumber> Expectations);
}
