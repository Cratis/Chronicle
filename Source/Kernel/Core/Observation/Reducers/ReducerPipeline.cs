// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Observation.Reducers.Clients;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Observation.Reducers;

/// <summary>
/// Represents an implementation of <see cref="IReducerPipeline"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ReducerPipeline"/> class.
/// </remarks>
/// <param name="readModel">The <see cref="ReadModelDefinition"/> the sink is for.</param>
/// <param name="sink"><see cref="ISink"/> to use in pipeline.</param>
/// <param name="objectComparer"><see cref="IObjectComparer"/> for comparing objects.</param>
/// <param name="readModelsCompliance">The <see cref="IReadModelsCompliance"/> for encrypting and decrypting compliance and security fields.</param>
/// <param name="eventStore">The <see cref="EventStoreName"/> this pipeline belongs to.</param>
/// <param name="eventStoreNamespace">The <see cref="EventStoreNamespaceName"/> this pipeline belongs to.</param>
/// <param name="ensureProvenance">Rechecks database eligibility before accessing the sink.</param>
/// <param name="guardWritesOnWatermark">Whether a write may be made conditional on advancing the read model's watermark.</param>
/// <param name="expandoObjectConverter">The converter used to serialize committed state for watchers.</param>
/// <param name="memoryGate">Optional <see cref="ReducerMemoryGate"/> that makes reduces of large states wait for room in the memory budget.</param>
/// <param name="owner">What the sink knows the writes by, or null when they are made without beginning an event in the sink.</param>
public partial class ReducerPipeline(
    ReadModelDefinition readModel,
    ISink sink,
    IObjectComparer objectComparer,
    IReadModelsCompliance readModelsCompliance,
    EventStoreName eventStore,
    EventStoreNamespaceName eventStoreNamespace,
    Func<Task> ensureProvenance,
    bool guardWritesOnWatermark = true,
    IExpandoObjectConverter? expandoObjectConverter = null,
    ReducerMemoryGate? memoryGate = null,
    ProjectionId? owner = null) : IReducerPipeline
{
    readonly string _memoryScope = $"{eventStore}/{eventStoreNamespace}/{readModel.Identifier}";

    readonly IExpandoObjectConverter _expandoObjectConverter = expandoObjectConverter ?? new ExpandoObjectConverter(new TypeFormats());

    /// <inheritdoc/>
    public ReadModelDefinition ReadModel { get; } = readModel;

    /// <inheritdoc/>
    public ISink Sink { get; } = sink;

    /// <inheritdoc/>
    public async Task BeginReplay(ReplayContext context)
    {
        await EnsureProvenance();
        await Sink.BeginReplay(context);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context)
    {
        await EnsureProvenance();
        return owner is null ? await Sink.EndReplay(context) : await Sink.EndReplay(context, owner);
    }

    /// <inheritdoc/>
    public async Task BeginBulk()
    {
        await EnsureProvenance();
        await Sink.BeginBulk();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> EndBulk()
    {
        await EnsureProvenance();
        return owner is null ? await Sink.EndBulk() : await Sink.EndBulk(owner);
    }

    /// <inheritdoc/>
    public void ReturnFailures(IEnumerable<FailedPartition> failures) => Sink.ReturnFailures(owner, failures);

    /// <inheritdoc/>
    public long StateSizeOf(Key partition) => memoryGate?.RememberedSizeOf(_memoryScope, partition) ?? 0;

    /// <inheritdoc/>
    public async Task<ReadModelChangeNotification?> Reduce(ReducerContext context, ReducerDelegate reducer, bool createNotification = true)
    {
        await EnsureProvenance();
        using var memoryTicket = memoryGate is null ? ReducerMemoryTicket.None : await memoryGate.Enter(_memoryScope, context.Key);
        using var sinkEvent = await BeginEvent(context);
        if (sinkEvent?.IsRefused == true && sinkEvent.End() is { } refusal)
        {
            // An earlier write of the partition failed and is handled again first, so there is no state to reduce from yet.
            throw new ReducerSinkWriteFailed([refusal]);
        }

        var storedInitial = await Sink.FindOrDefault(context.Key);
        if (memoryGate is not null)
        {
            await memoryGate.Observe(memoryTicket, _memoryScope, context.Key, storedInitial);
        }

        var stored = await Release(storedInitial);

        var result = await reducer(context.Events, stored.Released);

        // The client's own result stands. A refusal of the event stays in the sink, which reports it with its next failures.
        if (result.ObserverResult.State != ObserverSubscriberState.Ok) return null;

        var (notification, failures) = await Write(context, stored, result, sinkEvent, createNotification);
        if (failures.Length > 0)
        {
            throw new ReducerSinkWriteFailed(failures);
        }

        return notification;
    }

    static ExpandoObject? CreateComparisonSnapshot(ExpandoObject? initial, object? subject, JsonSchema schema)
    {
        if (initial is null) return null;

        // Reducer results do not carry sink bookkeeping or MongoDB's undeclared primary key.
        // Compare a copy so removing those fields cannot mutate a sink's cached instance.
        var snapshot = new ExpandoObject();
        var declaredProperties = schema.GetFlattenedProperties().Select(property => property.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var (name, value) in initial.Where(property =>
            (property.Key != "_id" && !WellKnownProperties.All.Contains(property.Key)) || declaredProperties.Contains(property.Key)))
        {
            ((IDictionary<string, object?>)snapshot)[name] = value;
        }
        if (subject is not null)
        {
            ((IDictionary<string, object?>)snapshot)[WellKnownProperties.Subject] = subject;
        }
        return snapshot;
    }

    ExpandoObject CreateComparisonResult(ExpandoObject result, object? storedSubject, JsonSchema schema)
    {
        if (storedSubject is not null || schema.HasSchemaMetadata()) return result;

        // SQL does not persist subjects for unprotected models. Compare without that transient metadata.
        var snapshot = new ExpandoObject();
        foreach (var (name, value) in result.Where(property => property.Key != WellKnownProperties.Subject))
        {
            ((IDictionary<string, object?>)snapshot)[name] = value;
        }
        return snapshot;
    }

    /// <summary>
    /// Begins the delivery of a partition in the sink, before its state is read.
    /// </summary>
    /// <param name="context">The <see cref="ReducerContext"/> of the partition.</param>
    /// <returns>The <see cref="SinkEvent"/>, or null when the pipeline has no owner or the sink does not need to know.</returns>
    /// <remarks>
    /// A batch is folded into one state, so it is one event to the sink, positioned at the first event of the batch.
    /// </remarks>
    async ValueTask<SinkEvent?> BeginEvent(ReducerContext context) => owner is null
        ? null
        : await Sink.BeginEvent(owner, context.Key, context.Events.First().Context.SequenceNumber, sharesDocuments: false);

    async Task<IEnumerable<FailedPartition>> Apply(PreparedWrite write, SinkEvent? sinkEvent) => sinkEvent is null
        ? await Sink.ApplyChanges(write.Key, write.Changeset, write.EventSequenceNumber, write.Mode)
        : (await Sink.ApplyChangesFor(sinkEvent, write.Key, write.Changeset, write.EventSequenceNumber, write.Mode, immediately: false)).FailedPartitions;

    /// <summary>
    /// Releases the state a partition's read model holds for the reducer.
    /// </summary>
    /// <param name="storedInitial">The state as the sink holds it, or null when there is none.</param>
    /// <returns>The <see cref="StoredState"/> of the partition.</returns>
    async Task<StoredState> Release(ExpandoObject? storedInitial)
    {
        if (storedInitial is null)
        {
            return new(null, null, null);
        }

        ((IDictionary<string, object?>)storedInitial).TryGetValue(WellKnownProperties.Subject, out var storedSubject);
        var released = await readModelsCompliance.Release(
            eventStore,
            eventStoreNamespace,
            ReadModel.GetTargetSchema(),
            storedInitial);
        return new(storedInitial, released, storedSubject);
    }

    /// <summary>
    /// Writes the state the reducer returned for a partition.
    /// </summary>
    /// <param name="context">The <see cref="ReducerContext"/> of the partition.</param>
    /// <param name="stored">The <see cref="StoredState"/> the partition was reduced from.</param>
    /// <param name="result">The <see cref="ReducerSubscriberResult"/> the reducer returned.</param>
    /// <param name="sinkEvent">The <see cref="SinkEvent"/> of the delivery, if any. It is ended here, also when the state did not change.</param>
    /// <param name="createNotification">Whether to build the notification of the change.</param>
    /// <returns>The change to notify watchers of, if any, and the partitions the sink reported as failed.</returns>
    async Task<(ReadModelChangeNotification? Notification, FailedPartition[] Failures)> Write(ReducerContext context, StoredState stored, ReducerSubscriberResult result, SinkEvent? sinkEvent, bool createNotification)
    {
        var write = await Prepare(context, stored, result);
        List<FailedPartition> failures = write is null ? [] : [.. await Apply(write, sinkEvent)];

        // The state can have been read before an earlier write of the partition was rejected, so an unchanged state is no proof either.
        if (sinkEvent?.End() is { } refusal)
        {
            failures.Add(refusal);
        }

        if (write is null || failures.Count > 0)
        {
            return (null, [.. failures]);
        }

        // The notification is a whole new copy of the state, so it is only built when something is watching.
        return (createNotification ? CreateNotification(context, result.ReadModelState, stored.Released, write.StoredState) : null, []);
    }

    /// <summary>
    /// Works out what to write for the state the reducer returned for a partition.
    /// </summary>
    /// <param name="context">The <see cref="ReducerContext"/> of the partition.</param>
    /// <param name="stored">The <see cref="StoredState"/> the partition was reduced from.</param>
    /// <param name="result">The <see cref="ReducerSubscriberResult"/> the reducer returned.</param>
    /// <returns>The <see cref="PreparedWrite"/>, or null when the state did not change.</returns>
    async Task<PreparedWrite?> Prepare(ReducerContext context, StoredState stored, ReducerSubscriberResult result)
    {
        var schema = ReadModel.GetTargetSchema();
        var storedInitial = stored.Stored;
        var initial = stored.Released;
        var identifier = context.Events.First().Context.ResolveComplianceIdentifier(context.Key);

        // Sinks apply encrypted differences to the stored snapshot, not the released schema-only state.
        // In-memory sinks also need its subject metadata when the subject itself has not changed.
        var changeset = new Changeset<AppendedEvent, ExpandoObject>(objectComparer, context.Events.First(), storedInitial ?? new ExpandoObject());
        var storedState = storedInitial;
        if (result.ReadModelState is null)
        {
            if (initial is not null)
            {
                changeset.Add(new Removed(initial));
            }
        }
        else
        {
            var encryptedState = await readModelsCompliance.Apply(
                eventStore,
                eventStoreNamespace,
                schema,
                identifier,
                result.ReadModelState);

            storedState = encryptedState;

            var initialForComparison = CreateComparisonSnapshot(initial, stored.Subject, schema);
            var resultForComparison = CreateComparisonResult(encryptedState, stored.Subject, schema);

            if (!objectComparer.Compare(initialForComparison, resultForComparison, out var differences))
            {
                // The comparer has no child identity for reducer-owned collections. A nested,
                // unindexed array path cannot be applied safely by sinks, so replace that collection.
                changeset.ReplaceState(encryptedState, differences.Collapse(initialForComparison, encryptedState));
            }
        }

        if (!changeset.HasChanges) return null;

        // A reducer read model is always keyed by event source id, so its per-document event stream is
        // monotonic and a redelivered batch can be recognized by the sequence number it carries. The batch
        // that creates the instance is written unconditionally — there is no document to compare against,
        // and a guarded write never inserts.
        //
        // The guard recognizes a redelivered batch by its LAST sequence number, so it neutralizes a redelivery
        // whose batches reproduce the original boundaries. A resume that re-cuts them does not: the step
        // restarts the cursor at the checkpoint's successor, and the driver's first page is a fixed document
        // count while later pages are size-limited, so resumed pages routinely straddle the watermark and the
        // already-applied prefix of such a batch is folded twice. Comparing against the last sequence number
        // rather than the first is the deliberate choice there: it double-counts a straddling batch instead of
        // dropping the part of it that is genuinely new. Closing the gap needs a per-document applied-range
        // ledger, which is a separate design.
        var mode = guardWritesOnWatermark && initial is not null
            ? SinkWriteMode.OnlyWhenAdvancingWatermark
            : SinkWriteMode.Always;
        return new(context.Key, changeset, context.Events.Last().Context.SequenceNumber, mode, storedState);
    }

    ReadModelChangeNotification CreateNotification(ReducerContext context, ExpandoObject? result, ExpandoObject? initial, ExpandoObject? storedState)
    {
        var schema = ReadModel.GetTargetSchema();
        var changeType = (result, initial) switch
        {
            (null, _) => ReadModelChangeType.Removed,
            (_, null) => ReadModelChangeType.Added,
            _ => ReadModelChangeType.Modified
        };
        var state = storedState ?? new ExpandoObject();
        var model = _expandoObjectConverter.ToJsonObject(state, schema);
        ReadModelChangeBookkeeping.CopyLegacySubjectLineage(state, model);
        var (subject, subjects) = ReadModelChangeBookkeeping.LineageOf(state);
        var last = context.Events.Last().Context;
        return new ReadModelChangeNotification(
            context.Key.ToString(),
            model,
            new ReadModelChangeContext(changeType, last.SequenceNumber, last.Occurred, last.CorrelationId)
            {
                Subject = subject,
                Subjects = subjects
            });
    }

    /// <summary>
    /// Represents the state a partition's read model holds when it is reduced.
    /// </summary>
    /// <param name="Stored">The state as the sink holds it, or null when there is none.</param>
    /// <param name="Released">The state released for the reducer, or null when there is none.</param>
    /// <param name="Subject">The subject the stored state carries, if any.</param>
    sealed record StoredState(ExpandoObject? Stored, ExpandoObject? Released, object? Subject);

    /// <summary>
    /// Represents what to write for a partition.
    /// </summary>
    /// <param name="Key">The <see cref="Key"/> of the partition.</param>
    /// <param name="Changeset">The changes to apply.</param>
    /// <param name="EventSequenceNumber">The sequence number of the last event reduced.</param>
    /// <param name="Mode">The <see cref="SinkWriteMode"/> to write with.</param>
    /// <param name="StoredState">The state the sink holds once the write is applied.</param>
    sealed record PreparedWrite(Key Key, Changeset<AppendedEvent, ExpandoObject> Changeset, EventSequenceNumber EventSequenceNumber, SinkWriteMode Mode, ExpandoObject? StoredState)
    {
        /// <summary>
        /// Gets the write as a <see cref="SinkPageWrite"/>.
        /// </summary>
        public SinkPageWrite AsPageWrite => new(Key, Changeset, EventSequenceNumber, Mode);
    }
}
