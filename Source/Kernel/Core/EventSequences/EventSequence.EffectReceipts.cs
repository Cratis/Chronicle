// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Occurrences;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventSequences.Branches;
using Cratis.Chronicle.Storage.Occurrences;
using Cratis.Monads;

using EffectReceipt = Cratis.Chronicle.Occurrences.EffectReceipt;
using StoredEffectReceipt = Cratis.Chronicle.Storage.Occurrences.EffectReceipt;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    IEffectReceiptStorage EffectReceiptStorage => _namespaceAppendStorage is { } bound ? bound : EventSequenceStorage as IEffectReceiptStorage ?? throw new OccurrencesStorageNotSupported();

    /// <summary>
    /// Gets the forked log for a receipt retry whose destination changed. Receipt identity is namespace-wide.
    /// </summary>
    BranchEventSequenceStorage? ForkedLogForOtherDestination => !_eventSequenceId.IsEventLog && _branchScope is not null
        ? storage.GetEventStore(_eventSequenceKey.EventStore).GetNamespace(_eventSequenceKey.Namespace)
            .GetEventSequence(Concepts.EventSequences.EventSequenceId.Log) as BranchEventSequenceStorage
        : null;

    /// <inheritdoc/>
    public async Task<AppendManyResult> AppendManyWithEffectReceipt(
        IEnumerable<EventToAppend> events,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        ConcurrencyScopes concurrencyScopes,
        EffectReceipt effectReceipt)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        return await AppendManyValidated(events, correlationId, causation, causedBy, concurrencyScopes, effectReceipt);
    }

    /// <inheritdoc/>
    public async Task<RecordEffectReceiptResult> RecordEffectReceipt(EffectReceipt effectReceipt, EffectOutcome outcome, IReadOnlyList<string> reasons)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var id = ReceiptId(effectReceipt);
        var (existing, _) = await FindStoredEffectReceipt(id);
        if (existing is not null) return new(EffectReceiptStatus.AlreadyRecorded, EffectReceiptConverters.ToDetails(existing));
        ValidateEffectReceipt(effectReceipt);
        ValidateReceiptOnlyOutcome(outcome);

        var receipt = new StoredEffectReceipt(id, new(new(effectReceipt.OccurrenceId), effectReceipt.Epoch), outcome, null, null, null, reasons, effectReceipt.Response, _timeProvider.GetUtcNow());
        var result = await WriteEffectReceiptForSettlement([], receipt);
        if (result == EffectReceiptWriteResult.Written) return new(EffectReceiptStatus.Recorded, EffectReceiptConverters.ToDetails(receipt));
        (existing, _) = await FindStoredEffectReceipt(id);
        if (existing is not null) return new(EffectReceiptStatus.AlreadyRecorded, EffectReceiptConverters.ToDetails(existing));

        // The command executor carries exceptions as a failed CommandResult on the wire, not a success status.
        throw new EffectReceiptUnsettled();
    }

    static void ValidateReceiptOnlyOutcome(EffectOutcome outcome)
    {
        if (outcome is not (EffectOutcome.NoEvents or EffectOutcome.Refused))
        {
            throw new InvalidEffectReceipt("Receipt-only writes must be NoEvents or Refused.");
        }
    }

    Task<(StoredEffectReceipt? Receipt, bool Inherited)> FindStoredEffectReceipt(string id) => FindStoredEffectReceipt(id, ForkedLogForOtherDestination);

    async Task<(StoredEffectReceipt? Receipt, bool Inherited)> FindStoredEffectReceipt(string id, BranchEventSequenceStorage? forkedLog) => _namespaceAppendStorage switch
    {
        { } bound => await bound.FindEffectReceipt(id, forkedLog),
        _ when EventSequenceStorage is BranchEventSequenceStorage branch => await branch.FindEffectReceipt(id),
        _ when forkedLog is not null => await forkedLog.FindEffectReceipt(id, EffectReceiptStorage.GetEffectReceipt),
        _ => (await EffectReceiptStorage.GetEffectReceipt(id), false)
    };

    async Task<AppendManyResult?> FindEffectReceipt(EffectReceipt effectReceipt, CorrelationId correlationId)
    {
        var (receipt, inherited) = await FindStoredEffectReceipt(ReceiptId(effectReceipt));
        if (receipt is null) return null;
        if (!inherited) await ReconcileEffectReceipt(receipt);

        return AlreadyRecorded(receipt, correlationId);
    }

    AppendManyResult AlreadyRecorded(StoredEffectReceipt receipt, CorrelationId correlationId) => new()
    {
        CorrelationId = correlationId,
        EffectAlreadyRecorded = true,
        EffectReceipt = EffectReceiptConverters.ToDetails(receipt)
    };

    async Task ReconcileEffectReceipt(StoredEffectReceipt receipt)
    {
        if (receipt.Outcome != EffectOutcome.Appended || receipt.EventSequenceId != _eventSequenceId || HasAccountedForEffectReceipt(receipt)) return;
        var first = receipt.FirstSequenceNumber!;
        var last = receipt.LastSequenceNumber!;
        await RefreshConstraintsIfChanged();
        var appendedEvents = new List<AppendedEvent>();
        var updates = new List<(ConstraintValidationContext Context, EventSequenceNumber SequenceNumber)>();
        for (var number = first; number <= last; number = number.Next())
        {
            var @event = await EventSequenceStorage.GetEventAt(number);
            appendedEvents.Add(@event);
            var context = @event.Context;
            if (!State.TailSequenceNumberPerEventType.TryGetValue(context.EventType.Id, out var tail) || tail < number)
            {
                State.TailSequenceNumberPerEventType[context.EventType.Id] = number;
            }

            // Establish index updates from the durable winner, never from the retry's possibly different payload.
            // Like reindexing, release protected content before hashing constraint values.
            var (content, personalProperties, blanked) = await ReadCommittedConstraintContent(@event);
            var update = _constraints!.Establish(context.EventSourceId, context.EventType.Id, content, context.EventSourceType, context.EventStreamType, context.EventStreamId, subject: ConstraintPersonalData.SubjectOf(context), personalProperties: personalProperties);
            update.BlankedPaths = blanked;
            updates.Add((update, number));
        }

        State.SequenceNumber = last.Next();
        await CompleteDurableAppend(appendedEvents, updates);
    }

    async Task<(ExpandoObject Content, IReadOnlyCollection<string> PersonalProperties, IReadOnlyList<string> BlankedPaths)> ReadCommittedConstraintContent(AppendedEvent @event)
    {
        var context = @event.Context;
        var ownSchema = await EventTypesStorage.FindStoredSchemaFor(context.EventType);
        if (ownSchema is null) return (@event.Content, [], []);

        var schema = await schemaCache.GetProtectionSchemaFor(_eventSequenceKey.EventStore, context.EventType.Id, context.EventType.Generation, ownSchema);
        var personalProperties = ConstraintPersonalData.PropertiesOf(schema);
        if (!schema.HasSchemaMetadata()) return (@event.Content, personalProperties, []);

        var subject = context.Subject.IsSet ? context.Subject.Value : context.EventSourceId.Value;
        var json = expandoObjectConverter.ToJsonObject(@event.Content, schema);
        var (released, blanked) = await jsonComplianceManagerProvider.ReleaseReportingBlankedPaths(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, schema, subject, json);
        return (expandoObjectConverter.ToExpandoObject(released, schema), personalProperties, blanked);
    }

    bool HasAccountedForEffectReceipt(StoredEffectReceipt receipt)
    {
        // Only the commit-before-ack window needs repair. Replaying an accounted-for range
        // would apply historical constraint claims over newer releases and dispatch events twice.
        return receipt.Outcome == EffectOutcome.Appended && State.SequenceNumber > receipt.LastSequenceNumber!;
    }

    async Task<Result<IEnumerable<AppendedEvent>, AppendManyResult>> AppendEffectToStorage(
        List<EventToAppendToStorage> events,
        EffectReceipt effectReceipt,
        CorrelationId correlationId)
    {
        var collisions = 0;
        while (true)
        {
            var result = await WriteEffectReceiptForSettlement(events, PrepareEffectReceipt(effectReceipt, events));
            if (result == EffectReceiptWriteResult.Written)
            {
                var (receipt, inherited) = await FindStoredEffectReceipt(ReceiptId(effectReceipt));
                if (receipt is null)
                {
                    return new AppendManyResult { CorrelationId = correlationId, Errors = [AppendError.EffectReceiptUnsettled] };
                }

                // Apply the same range guard after Written as after an ambiguous commit: an
                // acknowledged historical winner must not roll the grain or constraint index back.
                if (inherited || HasAccountedForEffectReceipt(receipt)) return AlreadyRecorded(receipt, correlationId);
                break;
            }
            var settled = await FindEffectReceipt(effectReceipt, correlationId);
            if (settled is not null) return settled;
            if (result != EffectReceiptWriteResult.DuplicateEventSequenceNumber)
            {
                return new AppendManyResult { CorrelationId = correlationId, Errors = [AppendError.EffectReceiptUnsettled] };
            }

            var next = (await EventSequenceStorage.GetTailSequenceNumber()).Next();
            await RenumberAppendMany(events, new(next));
            if (SequenceNumberCollisionsExhausted(++collisions))
            {
                return AppendManyResult.Failed(correlationId, [AppendError.EffectReceiptUnsettled]);
            }
            if (await ValidateAppendManyRetry(correlationId) is { } failure) return failure;
        }

        var appendedEvents = new List<AppendedEvent>();
        foreach (var @event in events)
        {
            appendedEvents.Add(await EventSequenceStorage.GetEventAt(@event.SequenceNumber));
        }

        return Result<IEnumerable<AppendedEvent>, AppendManyResult>.Success(appendedEvents);
    }

    async Task<EffectReceiptWriteResult> WriteEffectReceiptForSettlement(IEnumerable<EventToAppendToStorage> events, StoredEffectReceipt receipt)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        try
        {
            if (ForkedLogForOtherDestination is { } forkedLog && (await FindStoredEffectReceipt(receipt.Id, forkedLog)).Receipt is not null)
            {
                return EffectReceiptWriteResult.AlreadyRecorded;
            }

            return await EffectReceiptStorage.AppendManyWithEffectReceipt(events, receipt);
        }
        catch (Exception exception) when (_namespaceAppendStorage is null)
        {
            // A storage exception cannot establish whether the commit happened. Both callers settle by
            // receipt lookup, reconciling the durable winner or reporting EffectReceiptUnsettled on a miss.
            logger.ErrorAppendingMany(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, exception);
            return EffectReceiptWriteResult.TransactionConflicted;
        }
    }

    StoredEffectReceipt PrepareEffectReceipt(EffectReceipt effectReceipt, List<EventToAppendToStorage> events) => new(
        ReceiptId(effectReceipt),
        new(new(effectReceipt.OccurrenceId), effectReceipt.Epoch),
        events.Count > 0 ? EffectOutcome.Appended : EffectOutcome.NoEvents,
        events.Count > 0 ? _eventSequenceId : null,
        events.Count > 0 ? events[0].SequenceNumber : null,
        events.Count > 0 ? events[^1].SequenceNumber : null,
        [],
        effectReceipt.Response,
        _timeProvider.GetUtcNow());
}
