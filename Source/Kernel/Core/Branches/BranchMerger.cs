// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.EventTypes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks.Overlays;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents an implementation of <see cref="IBranchMerger"/>.
/// </summary>
/// <param name="grainFactory">The <see cref="IGrainFactory"/> for the branch catalog and the event sequences merged into.</param>
/// <param name="storage">The <see cref="IStorage"/> holding the events of the rehearsal or branch.</param>
/// <param name="namespaceRemover">The <see cref="INamespaceRemover"/> deleting what the rehearsal or branch stored.</param>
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
/// Once merged, the rehearsal or branch ends and what it stored is deleted: its event sequences and observers, and its
/// read models next to the namespace's.
/// </para>
/// </remarks>
public class BranchMerger(
    IGrainFactory grainFactory,
    IStorage storage,
    INamespaceRemover namespaceRemover,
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

    readonly TimeProvider _clock = clock ?? TimeProvider.System;

    /// <inheritdoc/>
    public async Task<int> Merge(EventStoreName eventStore, BranchScope scope, IEnumerable<EventSequenceNumber> selection)
    {
        var catalog = grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(eventStore, scope.Namespace));
        var branch = await catalog.Find(scope) ?? throw new BranchNotFoundForScope(scope);
        BranchLifecycle.EnsureMergeable(branch, _clock.GetUtcNow());

        var selected = selection.Select(_ => _.Value).ToHashSet();
        var eventStoreStorage = storage.GetEventStore(eventStore);
        var source = eventStoreStorage.GetNamespace(scope.ScopedNamespace);
        var target = eventStoreStorage.GetNamespace(scope.OriginNamespace);
        var sequences = await SequencesToMerge(source, selected.Count > 0);

        var plans = new List<SequenceMerge>();
        foreach (var sequenceId in sequences)
        {
            var events = await Read(source.GetEventSequence(sequenceId), FirstOwnEvent(branch, sequenceId), sequenceId.IsEventLog ? selected : []);
            if (sequenceId.IsEventLog && selected.Count > 0)
            {
                EnsureSelectionExists(scope, selected, events);
            }

            if (events.Count > 0)
            {
                plans.Add(new(sequenceId, events, await CheckOrigin(scope, branch, sequenceId, target.GetEventSequence(sequenceId), events)));
            }
        }

        var conflicts = plans.SelectMany(plan => plan.Origin.Conflicts.Select(eventSourceId => new BranchMergeConflict(plan.EventSequenceId, eventSourceId))).ToArray();
        if (conflicts.Length > 0)
        {
            throw new BranchMergeConflicts(scope, conflicts);
        }

        var content = new StoredConstraintEventContent(eventStore, scope.ScopedNamespace, eventStoreStorage.EventTypes, metadataManager, converter, schemaCache);
        foreach (var plan in plans)
        {
            await Append(eventStore, scope, plan, content);
        }

        var merged = plans.Sum(plan => plan.Events.Count);
        await catalog.RecordMerge(scope, merged);
        await Delete(eventStore, scope);
        return merged;
    }

    static async Task<IReadOnlyCollection<EventSequenceId>> SequencesToMerge(IEventStoreNamespaceStorage source, bool onlyTheEventLog)
    {
        if (onlyTheEventLog)
        {
            return [EventSequenceId.Log];
        }

        var sequences = await source.GetEventSequences();
        return [.. sequences.Where(id => id != EventSequenceId.System && BranchRules.IsBranched(id)).OrderBy(id => id.IsEventLog ? 0 : 1)];
    }

    /// <summary>
    /// Get the first event a rehearsal or branch appended itself. The event log of a branch reads its origin up to the
    /// fork point before its own events, which are numbered after it.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/> being merged.</param>
    /// <param name="sequenceId">The <see cref="EventSequenceId"/> being merged.</param>
    /// <returns>The <see cref="EventSequenceNumber"/> to read from.</returns>
    static EventSequenceNumber FirstOwnEvent(BranchDescriptor branch, EventSequenceId sequenceId) =>
        !branch.IsRehearsal && sequenceId.IsEventLog && branch.ForkPoint.IsActualValue ? branch.ForkPoint.Next() : EventSequenceNumber.First;

    static async Task<List<AppendedEvent>> Read(IEventSequenceStorage sequence, EventSequenceNumber from, HashSet<ulong> selected)
    {
        var events = new List<AppendedEvent>();
        using var cursor = await sequence.GetFromSequenceNumber(from);
        while (await cursor.MoveNext())
        {
            events.AddRange(cursor.Current.Where(@event => selected.Count == 0 || selected.Contains(@event.Context.SequenceNumber.Value)));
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

    static async Task<OriginCheck> CheckOrigin(BranchScope scope, BranchDescriptor branch, EventSequenceId sequenceId, IEventSequenceStorage origin, IEnumerable<AppendedEvent> events)
    {
        var conflicts = new List<EventSourceId>();
        var expectations = new Dictionary<EventSourceId, EventSequenceNumber>();
        var fallback = !branch.IsRehearsal && sequenceId.IsEventLog && branch.ForkPoint.IsActualValue ? branch.ForkPoint : EventSequenceNumber.BeforeFirst;
        foreach (var bySource in events.GroupBy(_ => _.Context.EventSourceId))
        {
            var watermark = bySource
                .Select(_ => BranchProvenance.WatermarkOf(_.Context.Causation) ?? fallback)
                .MinBy(_ => _.IsBeforeFirst ? 0UL : _.Value + 1)!;

            var tail = EventSequenceNumber.BeforeFirst;
            using var cursor = await origin.GetFromSequenceNumber(watermark.IsBeforeFirst ? EventSequenceNumber.First : watermark.Next(), bySource.Key);
            while (await cursor.MoveNext())
            {
                foreach (var @event in cursor.Current)
                {
                    tail = @event.Context.SequenceNumber;
                    if (BranchProvenance.MergedFrom(@event.Context.Causation) != scope.ScopedNamespace && !conflicts.Contains(bySource.Key))
                    {
                        conflicts.Add(bySource.Key);
                    }
                }
            }

            expectations[bySource.Key] = tail.IsBeforeFirst ? watermark : tail;
        }

        return new(conflicts, expectations);
    }

    async Task Append(EventStoreName eventStore, BranchScope scope, SequenceMerge plan, StoredConstraintEventContent content)
    {
        var sequence = grainFactory.GetEventSequence(plan.EventSequenceId, eventStore, scope.OriginNamespace);
        var schemas = storage.GetEventStore(eventStore).EventTypes;
        var expected = new Dictionary<EventSourceId, EventSequenceNumber>(plan.Origin.Expectations);
        foreach (var batch in plan.Events.Chunk(BatchSize))
        {
            var events = new List<EventToAppend>();
            var keys = new List<IdempotencyKey?>();
            var scopes = new Dictionary<EventSourceId, ConcurrencyScope>();
            foreach (var @event in batch)
            {
                var context = @event.Context;
                if (expected.Remove(context.EventSourceId, out var expectedTail))
                {
                    scopes[context.EventSourceId] = new ConcurrencyScope(expectedTail, true, null, null, null, null);
                }

                var released = await content.Release(@event);
                var schema = await schemas.GetFor(context.EventType.Id, context.EventType.Generation);
                events.Add(new EventToAppend(
                    context.EventSourceType,
                    context.EventSourceId,
                    context.EventStreamType,
                    context.EventStreamId,
                    context.EventType,
                    context.Tags,
                    converter.ToJsonObject(released, schema.Schema),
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

            var result = await sequence.AppendManyWithIdempotencyKeys(events, keys, CorrelationId.New(), [], Identity.System, new ConcurrencyScopes(scopes));
            if (!result.IsSuccess)
            {
                throw new BranchMergeAppendFailed(scope, plan.EventSequenceId, result);
            }
        }
    }

    async Task Delete(EventStoreName eventStore, BranchScope scope)
    {
        // The merge is recorded and its events are in the origin, so what is left is unreachable and only takes space:
        // a failure to delete it is logged rather than reported as a failed merge.
        try
        {
            await namespaceRemover.Remove(eventStore, scope.ScopedNamespace);
        }
        catch (Exception exception)
        {
            logger.FailedRemovingEvents(exception, scope.ScopedNamespace.Value);
        }

        var eventStoreStorage = storage.GetEventStore(eventStore);
        var @namespace = eventStoreStorage.GetNamespace(scope.Namespace);
        foreach (var readModel in await eventStoreStorage.ReadModels.GetAll())
        {
            try
            {
                var container = new Concepts.ReadModels.ReadModelContainerName(scope.Suffix.Apply(readModel.ContainerName.Value));
                var sink = await @namespace.Sinks.GetWithoutProvisioning(readModel with { ContainerName = container });
                await sink.Remove(container);
                await new OverlayTombstones(@namespace.BranchTombstones, scope.Suffix, readModel.ContainerName).Clear();
            }
            catch (Exception exception)
            {
                logger.FailedRemovingReadModel(exception, readModel.ContainerName.Value, scope.ScopedNamespace.Value);
            }
        }
    }

    sealed record SequenceMerge(EventSequenceId EventSequenceId, IReadOnlyCollection<AppendedEvent> Events, OriginCheck Origin);

    sealed record OriginCheck(IReadOnlyCollection<EventSourceId> Conflicts, IReadOnlyDictionary<EventSourceId, EventSequenceNumber> Expectations);
}
