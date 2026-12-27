// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences.Migrations;

internal static partial class EventTypeGenerationBackfillLogging
{
    [LoggerMessage(Level = LogLevel.Warning, Message = "Appended generation {Generation} is missing for event {SequenceNumber}; deriving from the highest stored base generation")]
    internal static partial void AppendedContentMissing(this ILogger logger, EventSequenceNumber sequenceNumber, EventTypeGeneration generation);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping backfill for event {SequenceNumber} in sequence {EventSequenceId} of namespace {Namespace}, of type {EventTypeId}, after two concurrent write conflicts; re-run the backfill for this event type to retry it")]
    internal static partial void BackfillConflicted(this ILogger logger, EventSequenceNumber sequenceNumber, EventSequenceId eventSequenceId, EventStoreNamespaceName @namespace, EventTypeId eventTypeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Generation backfill step for event type {EventTypeId} in namespace {Namespace} failed after skipping {Count} events due to concurrent write conflicts; run RerunEventTypeGenerationBackfill for this event type and namespace to add the missing generations")]
    internal static partial void BackfillSkippedEvents(this ILogger logger, EventTypeId eventTypeId, EventStoreNamespaceName @namespace, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping backfill for event {SequenceNumber} in sequence {EventSequenceId} of namespace {Namespace}, of type {EventTypeId}; it could not be migrated ({ExceptionType})")]
    internal static partial void BackfillEventSkipped(this ILogger logger, EventSequenceNumber sequenceNumber, EventSequenceId eventSequenceId, EventStoreNamespaceName @namespace, EventTypeId eventTypeId, string exceptionType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Generation backfill step for event type {EventTypeId} in namespace {Namespace} failed after skipping {Count} events that could not be migrated")]
    internal static partial void BackfillMigrationFailures(this ILogger logger, EventTypeId eventTypeId, EventStoreNamespaceName @namespace, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Generation backfill stopped because {Reason} ({ExceptionType}); the scan did not finish and no event is reported as skipped; run RerunEventTypeGenerationBackfill for this event type and namespace")]
    internal static partial void BackfillScanStopped(this ILogger logger, string reason, string exceptionType);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Skipping backfill for event {SequenceNumber} of type {EventTypeId}; source generation {Generation} is not in the event type definition")]
    internal static partial void SourceGenerationNotDefined(this ILogger logger, EventSequenceNumber sequenceNumber, EventTypeId eventTypeId, EventTypeGeneration generation);

    [LoggerMessage(Level = LogLevel.Information, Message = "Generation backfill completed successfully for event type {EventTypeId}")]
    internal static partial void BackfillCompleted(this ILogger logger, EventTypeId eventTypeId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Generation backfill completed with failures for event type {EventTypeId}")]
    internal static partial void BackfillFailed(this ILogger logger, EventTypeId eventTypeId);
}
