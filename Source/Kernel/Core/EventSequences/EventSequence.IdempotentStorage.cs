// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    static bool IsDurableInItsOwnSlot(IdentitiesAlreadyDurable durable, List<EventToAppendToStorage> batch) =>
        batch.Exists(@event => @event.Identity is { } identity && durable.Receipts.TryGetValue(identity.Id, out var receipt) && receipt.SequenceNumber == @event.SequenceNumber);

    async Task StoreKeyedBatch(List<KeyedAppend> requests, List<EventToAppendToStorage> batch, List<ConstraintValidationContext> contexts, CorrelationId correlationId, ConcurrencyScopes scopes, IReadOnlyCollection<KeyedAppend>? batchRequests = null)
    {
        if (!await MayAppendAsync()) throw new ReservedEventSequenceName(_eventSequenceId);
        var retriedNonCommit = false;
        var collisions = 0;
        while (batch.Count > 0)
        {
            var remainingScopes = RemainingScopes(requests, scopes, batchRequests);
            var concurrencyChecked = remainingScopes.ShouldAllBeValidated;
            using var concurrencyCheck = BeginConcurrencyValidation(remainingScopes);
            Result<IEnumerable<AppendedEvent>, AppendManyStorageFailure> result;
            try
            {
                result = await PublicationStorage.AppendManyWithIdentities(batch);
            }
            catch (EventsNotCommitted)
            {
                result = (AppendManyStorageFailure)new IdentitiesAlreadyDurable(new Dictionary<string, StoredEventPublication>());
            }
            catch (Exception) when (_namespaceAppendStorage is null)
            {
                await SettleUnknownKeyedAppend(requests, batch, contexts, correlationId, concurrencyChecked);
                return;
            }

            if (result.IsSuccess)
            {
                var settled = await SettleAppendedBatch(result.GetResult().ToList(), batch, correlationId, null);
                if (settled.Failure is not null)
                {
                    await SettleUnknownKeys(requests, correlationId);
                    return;
                }
                await CompleteKeyedAppend(requests, batch, contexts, settled.Events, correlationId, concurrencyChecked);
                return;
            }

            var failure = result.GetError();

            // Decided before anything is renumbered or removed: an event without a key has nothing else that keeps it from being
            // stored again when this batch took the numbers itself. Storage settles the keys before it reports a taken number.
            if (_namespaceAppendStorage is null && batch.Exists(@event => @event.Identity is null) && (failure.IsT0 || IsDurableInItsOwnSlot(failure.AsT1, batch)))
            {
                var (owner, own) = await FindOwnerOfTakenSlots(batch);
                if (owner == TakenSlotsOwner.ThisAppend)
                {
                    await CompleteKeyedAppend(requests, batch, contexts, own, correlationId, concurrencyChecked);
                    return;
                }
                if (owner == TakenSlotsOwner.Unknown)
                {
                    MarkAppendOutcomeUnknown(batch[0].SequenceNumber);
                    await SettleUnknownKeys(requests, correlationId);
                    return;
                }
            }

            if (failure.IsT0)
            {
                HandleAppendedDuplicateEventForMany(batch, failure.AsT0.NextAvailableSequenceNumber);
                if (SequenceNumberCollisionsExhausted(++collisions))
                {
                    FinishAbsentKeys(requests, AppendResult.Failed(correlationId, [AppendError.SequenceNumberCollisionsPersisted]).ReportingConcurrencyCheck(concurrencyChecked));
                    return;
                }
                if (await ValidateAppendManyRetry(correlationId) is { } violation)
                {
                    await SettleConcurrencyFailure(requests, correlationId, violation.ConcurrencyViolations, remainingScopes);
                    return;
                }
                continue;
            }

            // A reported non-commit permits exactly one write of the still-absent remainder.
            await SettleKeys(requests, correlationId);
            if (requests.Exists(request => request.Result?.IsSuccess == false))
            {
                FinishAbsentKeys(requests, requests.First(request => request.Result?.IsSuccess == false).Result!.Result);
                return;
            }
            if (requests.TrueForAll(request => request.Result is not null)) return;
            if (retriedNonCommit)
            {
                foreach (var request in requests.Where(request => request.Result is null))
                {
                    request.Result = new(AppendResult.Failed(correlationId, [request.Key is { } key
                        ? IdempotencyRefusals.Unsettled(key)
                        : AppendError.BatchNotCommittedAfterRetry]));
                }
                return;
            }
            retriedNonCommit = true;
            for (var index = requests.Count - 1; index >= 0; index--)
            {
                if (requests[index].Result is null) continue;
                requests.RemoveAt(index);
                batch.RemoveAt(index);
                contexts.RemoveAt(index);
            }
            _appendTailUncertain = true;
            await RefreshUncertainAppendTail();
            var number = State.SequenceNumber;
            for (var index = 0; index < batch.Count; index++)
            {
                batch[index] = batch[index] with { SequenceNumber = number };
                number = number.Next();
            }
            remainingScopes = RemainingScopes(requests, scopes, batchRequests);
            using var remainderCheck = BeginConcurrencyValidation(remainingScopes);
            if (await ValidateAppendManyRetry(correlationId) is { } retryViolation)
            {
                await SettleConcurrencyFailure(requests, correlationId, retryViolation.ConcurrencyViolations, remainingScopes);
                return;
            }
        }
    }

    async Task SettleUnknownKeyedAppend(List<KeyedAppend> requests, List<EventToAppendToStorage> batch, List<ConstraintValidationContext> contexts, CorrelationId correlationId, bool concurrencyChecked)
    {
        MarkAppendOutcomeUnknown(batch[0].SequenceNumber);
        var readBack = await ReadBackAppend(batch);
        if (readBack is not null)
        {
            await CompleteKeyedAppend(requests, batch, contexts, readBack, correlationId, concurrencyChecked);
            return;
        }
        await SettleUnknownKeys(requests, correlationId);
    }

    async Task SettleUnknownKeys(List<KeyedAppend> requests, CorrelationId correlationId)
    {
        try
        {
            await SettleKeys(requests, correlationId);
        }
        catch (Exception) when (_namespaceAppendStorage is null)
        {
            // A failed probe establishes neither a commit nor absence. Never report a non-commit here.
            FinishAbsentKeys(requests, AppendResult.Failed(correlationId, [AppendError.AppendOutcomeUnknown]));
            return;
        }
        FinishAbsentKeys(requests, AppendResult.Failed(correlationId, [AppendError.AppendOutcomeUnknown]));
    }

    async Task CompleteKeyedAppend(List<KeyedAppend> requests, List<EventToAppendToStorage> batch, List<ConstraintValidationContext> contexts, List<AppendedEvent> appended, CorrelationId correlationId, bool concurrencyChecked)
    {
        var next = batch[^1].SequenceNumber.Next();
        if (State.SequenceNumber < next) State.SequenceNumber = next;
        await CompleteConfirmedAppend(appended, contexts.Zip(batch, (context, @event) => (context, @event.SequenceNumber)));
        for (var index = 0; index < requests.Count; index++)
        {
            requests[index].Result = new(AppendResult.Success(correlationId, batch[index].SequenceNumber).ReportingConcurrencyCheck(concurrencyChecked));
            if (requests[index].Key is { } key) logger.KeyedAppendSettled(key, batch[index].SequenceNumber);
        }
    }
}
