// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Holds log messages for <see cref="EventSequence"/>.
/// </summary>
internal static partial class EventSequenceLogMessages
{
    [LoggerMessage(LogLevel.Warning, "Could not find the rehearsals and branches a changed event reaches")]
    internal static partial void FailedFindingRehearsalsAndBranchesForChange(this ILogger<EventSequence> logger, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not replay observer {ObserverId} in {Scoped} after an event it sees was changed")]
    internal static partial void FailedReplayingAfterChange(this ILogger<EventSequence> logger, Exception exception, ObserverId observerId, EventStoreNamespaceName scoped);

    [LoggerMessage(LogLevel.Warning, "Observer {ObserverId} refused to replay in {Scoped} after an event it sees was changed")]
    internal static partial void ReplayRefusedAfterChange(this ILogger<EventSequence> logger, ObserverId observerId, EventStoreNamespaceName scoped);

    [LoggerMessage(LogLevel.Debug, "Settled append key {Key} at sequence number {SequenceNumber}")]
    internal static partial void KeyedAppendSettled(this ILogger<EventSequence> logger, IdempotencyKey key, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Refused append key {Key} at sequence number {SequenceNumber}")]
    internal static partial void KeyedAppendRefused(this ILogger<EventSequence> logger, IdempotencyKey key, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Settling append key {Key} again at sequence number {SequenceNumber}")]
    internal static partial void KeyedAppendSettlingAgain(this ILogger<EventSequence> logger, IdempotencyKey key, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Warning, "Event sequence '{EventSequenceId}' for event store {EventStore} on namespace {Namespace} uses a reserved name; writes to it are refused. Rename or export it")]
    internal static partial void RefusedReservedEventSequenceName(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Event sequence '{EventSequenceId}' for event store {EventStore} on namespace {Namespace} resolves to the built-in event sequence '{Destination}'; writes to it are refused")]
    internal static partial void RefusedReservedDestination(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceId destination);

    [LoggerMessage(LogLevel.Warning, "Could not verify that event sequence '{EventSequenceId}' for event store {EventStore} on namespace {Namespace} does not share storage with a built-in event sequence; the write is refused")]
    internal static partial void FailedResolvingReservedDestination(this ILogger<EventSequence> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Warning, "Failed reconciling namespace subscriptions for event store {EventStore} in namespace {Namespace}. The next event-log timer tick will retry")]
    internal static partial void FailedReconcilingNamespaceSubscriptions(this ILogger<EventSequence> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Failed reconciling pattern capture for event store {EventStore} in namespace {Namespace}. The next event-log timer tick will retry")]
    internal static partial void FailedReconcilingPatternCapture(this ILogger<EventSequence> logger, Exception exception, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Debug, "Appending '{EventType}' for EventSourceId {EventSourceId} with sequence number {SequenceNumber} to event sequence '{EventSequenceId} for event store {EventStore} on namespace {Namespace}")]
    internal static partial void Appending(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventType eventType, EventSourceId eventSourceId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Duplicate  '{EventType}' for EventSourceId {EventSourceId} with sequence number {SequenceNumber} to event sequence '{EventSequenceId} for event store {EventStore} on namespace {Namespace}")]
    internal static partial void DuplicateEvent(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventType eventType, EventSourceId eventSourceId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Revising event @ {SequenceNumber} in event sequence {EventSequenceId} - event type '{EventType}' for event store '{EventStore}' on namespace {Namespace}")]
    internal static partial void Revising(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventType eventType, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Error, "Failed appending event type '{EventType}' at sequence {SequenceNumber} for event source type {EventSourceType} and event source id {EventSourceId} to stream {EventSequenceId} for event store '{EventStore}' on namespace {Namespace}")]
    internal static partial void ErrorAppending(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventType eventType, EventSequenceId eventSequenceId, EventSourceType eventSourceType, EventSourceId eventSourceId, EventSequenceNumber sequenceNumber, Exception exception);

    [LoggerMessage(LogLevel.Information, "Redacting event @ {SequenceNumber} in event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace}")]
    internal static partial void Redacting(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Information, "Redacting events with event source id {EventSourceId} and event types {EventTypes} in event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace}")]
    internal static partial void RedactingMultiple(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSourceId eventSourceId, IEnumerable<EventType> eventTypes);

    [LoggerMessage(LogLevel.Critical, "A critical error occurred while appending many events after successfully validating all event constraints. One or more events was committed while they should have been rolled back and not been written to the event store")]
    internal static partial void FailedDuringAppendingManyEvents(this ILogger<EventSequence> logger);

    [LoggerMessage(LogLevel.Debug, "Getting tail sequence number for event types from event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} for event types {EventTypes}")]
    internal static partial void GettingTailSequenceNumberForEventTypes(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IEnumerable<EventType> eventTypes);

    [LoggerMessage(LogLevel.Debug, "Sequence number is {SequenceNumber} when getting tail sequence number for event types from event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} for event types {EventTypes}")]
    internal static partial void ResultForGettingTailSequenceNumberForEventTypes(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IEnumerable<EventType> eventTypes, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Error, "Failed getting tail sequence number for event types from event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} for event types {EventTypes}")]
    internal static partial void FailedGettingTailSequenceNumberForEventTypes(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, IEnumerable<EventType> eventTypes, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Getting tail sequence number greater or equal than {SequenceNumber} for event types from event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} for event types {EventTypes}")]
    internal static partial void GettingNextSequenceNumberGreaterOrEqualThan(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber, IEnumerable<EventType> eventTypes);

    [LoggerMessage(LogLevel.Error, "Failed getting tail sequence number greater or equal than {SequenceNumber} for event types from event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} for event types {EventTypes}")]
    internal static partial void FailedGettingNextSequenceNumberGreaterOrEqualThan(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber, IEnumerable<EventType> eventTypes, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Sequence number is {Result} when getting tail sequence number greater or equal than {SequenceNumber} for event types from event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} for event types {EventTypes}")]
    internal static partial void NextSequenceNumberGreaterOrEqualThan(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber, IEnumerable<EventType> eventTypes, EventSequenceNumber result);

    [LoggerMessage(LogLevel.Error, "Failed appending many events in event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace}")]
    internal static partial void ErrorAppendingMany(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Append to event sequence {EventSequenceId} gave up after {Attempts} sequence number collisions")]
    internal static partial void SequenceNumberCollisionsExhausted(this ILogger<EventSequence> logger, EventSequenceId eventSequenceId, int attempts);

    [LoggerMessage(LogLevel.Error, "Append outcome unknown from slot {First} in event sequence {EventSequenceId} for event store {EventStore} on namespace {Namespace}. Check the correlation id before appending again")]
    internal static partial void AppendOutcomeUnknown(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceNumber first);

    [LoggerMessage(LogLevel.Debug, "Grain.EventSequence.AppendMany calling storage with {Count} events for {EventSequenceId} for event store {EventStore} on namespace {Namespace}")]
    internal static partial void AppendManyCallingStorage(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, int count);

    [LoggerMessage(LogLevel.Debug, "Grain.EventSequence.AppendMany received {Count} appended events for {EventSequenceId} for event store {EventStore} on namespace {Namespace}")]
    internal static partial void AppendManyReceived(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, int count);

    [LoggerMessage(LogLevel.Warning, "Grain.EventSequence.AppendMany result was not success for {EventSequenceId} for event store {EventStore} on namespace {Namespace}")]
    internal static partial void AppendManyResultNotSuccess(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId);

    [LoggerMessage(LogLevel.Debug, "Duplicate event detected during AppendMany with sequence number {SequenceNumber} in event sequence '{EventSequenceId} for event store {EventStore} on namespace {Namespace}")]
    internal static partial void DuplicateEventInMany(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventSequenceNumber sequenceNumber);

    [LoggerMessage(LogLevel.Error, "Failed persisting the warm-start state snapshot after appending in event sequence {EventSequenceId} for event store {EventStore} on namespace {Namespace}. The next activation re-derives it from the event tail")]
    internal static partial void FailedPersistingStateAfterAppends(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed enqueueing {Count} durably appended events for live delivery in event sequence {EventSequenceId} for event store {EventStore} on namespace {Namespace}. Spilling the queues to catch-up")]
    internal static partial void FailedEnqueueingAppendedEvents(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, int count, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed spilling the appended-events queues to catch-up in event sequence {EventSequenceId} for event store {EventStore} on namespace {Namespace} (attempt {Attempt}). Retrying in {RetryDelay}")]
    internal static partial void FailedSpillingAppendedEventsQueuesToCatchup(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, int attempt, TimeSpan retryDelay, Exception exception);

    [LoggerMessage(LogLevel.Information, "Spilled the appended-events queues to catch-up in event sequence {EventSequenceId} for event store {EventStore} on namespace {Namespace} after {FailedAttempts} failed attempt(s)")]
    internal static partial void RecoveredSpillingAppendedEventsQueuesToCatchup(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, int failedAttempts);

    [LoggerMessage(LogLevel.Warning, "Event type '{EventType}' has no declared visibility, as it was registered by a client that predates public event types. Allowing append to event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace} - upgrade the client to have visibility enforced")]
    internal static partial void EventTypeVisibilityNotSpecified(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventType eventType);

    [LoggerMessage(LogLevel.Warning, "Refused appending event type '{EventType}' to event sequence {EventSequenceId} for event store '{EventStore}' on namespace {Namespace}: {Reason}")]
    internal static partial void EventTypeVisibilityRefused(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, EventSequenceId eventSequenceId, EventType eventType, string reason);

    [LoggerMessage(LogLevel.Warning, "Failed telling the rehearsals of namespace {Namespace} in event store '{EventStore}' that production appended; they copy the events before their next event or at the next notification")]
    internal static partial void FailedNotifyingRehearsals(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not wake the scheduled appends of namespace {Namespace} in event store '{EventStore}' after an append committed schedules; they are stored and the next reminder delivers them")]
    internal static partial void ScheduledAppendsCouldNotBeArmed(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Could not read back a schedule of event sequence '{EventSequenceId}' in namespace {Namespace} of event store '{EventStore}' after its append was confirmed; the outcome of the schedule is reported as unknown")]
    internal static partial void ScheduleCouldNotBeReadBack(this ILogger<EventSequence> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, string eventSequenceId, Exception exception);
}
