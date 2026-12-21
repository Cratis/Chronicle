// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Diagnostics.OpenTelemetry.Tracing;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    /// <summary>
    /// Tracks the current append's scopes for renumbered retries.
    /// </summary>
    /// <remarks>
    /// Appends do not interleave on this grain; the disposable restores scopes even after a failed append.
    /// </remarks>
    Func<ValueTask<IEnumerable<ConcurrencyViolation>>>? _concurrencyValidationForRetry;

    async Task<AppendResult> AppendValidated(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        IEnumerable<Tag> tags,
        ConcurrencyScope concurrencyScope,
        DateTimeOffset? occurred,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags,
        EventSourceName? eventSource,
        EventPublication? publication = null,
        EventSequenceNumber? compensationFor = null)
    {
        var started = System.Diagnostics.Stopwatch.GetTimestamp();
        using var span = activitySource.Append();
        span?.Activity?.Tag(_eventSequenceKey.EventStore);
        span?.Activity?.Tag(_eventSequenceKey.Namespace);
        span?.Activity?.Tag(_eventSequenceKey.EventSequenceId);
        span?.Activity?.Tag(eventSourceType);
        span?.Activity?.Tag(eventSourceId, _spanIdentifiers);
        span?.Activity?.Tag(eventType);
        try
        {
            await EnsureNamespaceForAppend();
            var result = await AppendValidatedCore(eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, content, correlationId, causation, causedBy, tags, concurrencyScope, occurred, subject, namedTags, eventSource, publication, compensationFor);
            span?.Activity?.RecordAppendOutcome(result);
            return result;
        }
        catch (Exception ex)
        {
            span?.Activity?.RecordFailure(ex);
            throw;
        }
        finally
        {
            _metrics?.AppendDuration(System.Diagnostics.Stopwatch.GetElapsedTime(started), _eventSequenceKey.EventSequenceId);
        }
    }

    async Task<AppendResult> AppendValidatedCore(
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        JsonObject content,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        Identity causedBy,
        IEnumerable<Tag> tags,
        ConcurrencyScope concurrencyScope,
        DateTimeOffset? occurred,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags,
        EventSourceName? eventSource,
        EventPublication? publication = null,
        EventSequenceNumber? compensationFor = null)
    {
        try
        {
            if (await TryReconcilePublication(publication, eventType, correlationId) is { } reconciled) return reconciled;

            if (IsFencedByMerge(eventSourceId)) return AppendResult.Failed(correlationId, [AppendError.EventSourceIsBeingMerged]);

            await RefreshConstraintsIfChanged();
            if (await RefusedByPendingConstraintIndex([eventType.Id]))
            {
                return AppendResult.Failed(correlationId, [AppendError.ConstraintIndexUnavailable]);
            }
            var resolvedEventSourceType = await EventSourceResolution.Resolve(EventSourcesStorage, eventSource, eventSourceType, eventStreamType, correlationId);
            if (resolvedEventSourceType.TryGetError(out var eventSourceError))
            {
                return eventSourceError;
            }

            eventSourceType = resolvedEventSourceType.GetResult();
            var getValidAndCompliantEvent = await GetValidAndCompliantEvent(eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, content, correlationId, subject);
            if (getValidAndCompliantEvent.TryGetError(out var error))
            {
                return error;
            }

            var (compliantEvent, compliantContent, constraintContext) = getValidAndCompliantEvent.GetResult();
            using var concurrencyCheck = BeginConcurrencyValidation(eventSourceId, concurrencyScope);
            var maybeConcurrencyViolation = await ConcurrencyValidator.Validate(eventSourceId, concurrencyScope);
            if (maybeConcurrencyViolation.TryGetValue(out var concurrencyViolation))
            {
                return AppendResult.Failed(correlationId, concurrencyViolation).ReportingConcurrencyCheck(concurrencyScope.ShouldBeValidated);
            }

            var appendResult = await AppendValidAndCompliantEvent(
                eventSourceType,
                eventSourceId,
                eventStreamType,
                eventStreamId,
                eventType,
                correlationId,
                causation,
                causedBy,
                tags,
                compliantEvent,
                content,
                constraintContext,
                occurred,
                subject,
                namedTags,
                eventSource,
                publication,
                compensationFor);

            return appendResult.ReportingConcurrencyCheck(concurrencyScope.ShouldBeValidated);
        }
        catch (Exception ex) when (_namespaceAppendStorage is null)
        {
            return HandleAppendEventException(ex, eventSourceType, eventSourceId, eventType, eventStreamId, correlationId);
        }
    }

    async Task<AppendResult?> TryReconcilePublication(EventPublication? publication, EventType eventType, CorrelationId correlationId)
    {
        if (publication is null) return null;

        var publicationStorage = PublicationStorage;
        if (!(await publicationStorage.TryGetPublication(publication)).TryGetValue(out var receipt)) return null;

        await ReconcileExistingPublication(receipt, eventType);
        return AppendResult.Success(correlationId, receipt.SequenceNumber);
    }

    async Task<bool> RefusedByPendingConstraintIndex(IReadOnlyCollection<EventTypeId> eventTypeIds)
    {
        await PrepareConstraintIndexes(eventTypeIds);
        if (!eventTypeIds.Any(IsGovernedByPendingIndex)) return false;

        _metrics?.ConstraintIndexRefused();
        return true;
    }

    IDisposable BeginConcurrencyValidation(EventSourceId eventSourceId, ConcurrencyScope scope) =>
        BeginConcurrencyValidation(new ConcurrencyScopes(new Dictionary<EventSourceId, ConcurrencyScope> { [eventSourceId] = scope }));

    IDisposable BeginConcurrencyValidation(ConcurrencyScopes scopes) => BeginConcurrencyValidation(() => ConcurrencyValidator.Validate(scopes));

    IDisposable BeginConcurrencyValidation(ConcurrencyScopeConjunctions scopes) => BeginConcurrencyValidation(() => ConcurrencyValidator.Validate(scopes));

    IDisposable BeginConcurrencyValidation(Func<ValueTask<IEnumerable<ConcurrencyViolation>>> validate)
    {
        var previous = _concurrencyValidationForRetry;
        _concurrencyValidationForRetry = validate;
        return Disposable.Create(() => _concurrencyValidationForRetry = previous);
    }

    async Task<IEnumerable<ConcurrencyViolation>> ValidateRetryConcurrency() =>
        _concurrencyValidationForRetry is { } validate ? await validate() : [];

    async Task<AppendResult?> ValidateAppendRetry(CorrelationId correlationId)
    {
        var violation = (await ValidateRetryConcurrency()).FirstOrDefault();
        return violation is not null ? AppendResult.Failed(correlationId, violation) : null;
    }

    async Task<AppendManyResult?> ValidateAppendManyRetry(CorrelationId correlationId)
    {
        var violations = (await ValidateRetryConcurrency()).ToArray();
        return violations.Length > 0 ? AppendManyResult.Failed(correlationId, violations) : null;
    }

    /// <summary>
    /// Brings the grain state and the post-append side effects in line with a publication that is already durable.
    /// </summary>
    /// <param name="receipt">The <see cref="EventPublicationReceipt"/> of the durable publication.</param>
    /// <param name="eventType">The <see cref="EventType"/> that was published.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The publication can be durable while the activation that wrote it crashed before it advanced the sequence
    /// number, the per event type tail, handed the event to the observers or updated the constraint indexes. A retry
    /// finding the receipt must therefore finish that work instead of just reporting success. Index repair
    /// folds stored history, never retry content, so later changes and removals remain authoritative.
    /// </remarks>
    async Task ReconcileExistingPublication(EventPublicationReceipt receipt, EventType eventType)
    {
        var appendedEvent = await EventSequenceStorage.GetEventAt(receipt.SequenceNumber);
        if (State.SequenceNumber <= receipt.SequenceNumber)
        {
            MarkConstraintIndexGap(State.SequenceNumber);
            State.SequenceNumber = receipt.SequenceNumber.Next();
        }

        if (!State.TailSequenceNumberPerEventType.TryGetValue(eventType.Id, out var tail) || tail < receipt.SequenceNumber)
        {
            State.TailSequenceNumberPerEventType[eventType.Id] = receipt.SequenceNumber;
        }

        await RefreshConstraintsIfChanged();
        SynchronizeIndexedDefinitions();
        if (receipt.SequenceNumber >= State.ConstraintIndexWatermark!)
        {
            MarkConstraintIndexGap(State.ConstraintIndexWatermark!);
            await RepairConstraintIndexesBeforeAppend();
        }
        await CompleteDurableAppend([appendedEvent], []);
    }

    /// <summary>
    /// Enforces that only public event types go to the outbox and no public event type goes to the event log.
    /// </summary>
    /// <param name="eventType">The <see cref="EventType"/> being appended.</param>
    /// <param name="eventSchema">The registered <see cref="EventTypeSchema"/> carrying the visibility.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> of the append.</param>
    /// <returns>A failed <see cref="AppendResult"/> when refused, otherwise nothing.</returns>
    /// <remarks>
    /// An unspecified visibility comes from a client that predates public event types and is allowed with a
    /// warning, once per event type per activation, so existing systems keep working.
    /// </remarks>
    AppendResult? EnforceEventTypeVisibility(EventType eventType, EventTypeSchema eventSchema, CorrelationId correlationId)
    {
        var isOutbox = _eventSequenceId == EventSequenceId.Outbox;
        var isEventLog = _eventSequenceId == EventSequenceId.Log;
        if (!isOutbox && !isEventLog)
        {
            return null;
        }

        switch (eventSchema.Visibility)
        {
            case EventTypeVisibility.Private when isOutbox:
                logger.EventTypeVisibilityRefused(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventType, "the event type is private and only public event types can be appended to the outbox");
                return AppendResult.Failed(correlationId, [AppendError.PrivateEventTypeCannotBeAppendedToOutbox]);

            case EventTypeVisibility.Public when isEventLog:
                logger.EventTypeVisibilityRefused(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventType, "the event type is public and public events are produced from private events, not appended to the event log");
                return AppendResult.Failed(correlationId, [AppendError.PublicEventTypeCannotBeAppendedToEventLog]);

            case EventTypeVisibility.Unspecified when _unspecifiedVisibilityWarned.Add(eventType.Id):
                logger.EventTypeVisibilityNotSpecified(_eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId, eventType);
                return null;

            default:
                return null;
        }
    }
}
