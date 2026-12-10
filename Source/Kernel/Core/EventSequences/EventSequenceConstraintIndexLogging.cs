// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.Constraints;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.EventSequences;

internal static partial class EventSequenceConstraintIndexLogging
{
    [LoggerMessage(Message = "Constraint rebuild {RunId} on {Sequence} is still holding {Constraints} after {Held}; job step is {Step}")]
    internal static partial void ConstraintIndexRebuildHeld(this ILogger<EventSequence> logger, LogLevel level, EventSequenceKey sequence, ConstraintIndexRebuildRunId runId, string constraints, TimeSpan held, string step);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Releasing constraint rebuild {RunId} on {Sequence} for {Constraints} because its job step is {Step}; catching the index up from the event sequence")]
    internal static partial void ReleasingConstraintIndexRebuildAfterStepEnded(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintIndexRebuildRunId runId, string constraints, string step);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not read the job step of constraint rebuild {RunId} on {Sequence}")]
    internal static partial void ConstraintIndexRebuildLivenessUnreadable(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintIndexRebuildRunId runId, Exception? exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Could not release constraint rebuild {RunId} on {Sequence}; retrying at the next check")]
    internal static partial void ConstraintIndexRebuildReleaseFailed(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintIndexRebuildRunId runId, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ignoring late Starting for finished constraint rebuild {RunId} on {Sequence}")]
    internal static partial void IgnoringFinishedConstraintIndexRebuild(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintIndexRebuildRunId runId);

    [LoggerMessage(Level = LogLevel.Error, Message = "Constraint {Constraint} on {Sequence} had index outcome {Outcome} at {Position}, watermark {Watermark}, exclusive tail {Tail}")]
    internal static partial void ConstraintIndexUpdateOutcome(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintName constraint, EventSequenceNumber position, EventSequenceNumber watermark, EventSequenceNumber tail, ConstraintIndexUpdateOutcome outcome, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Constraint {Constraint} on {Sequence} has an unconfirmed catch-up write below {Boundary}, watermark {Watermark}, exclusive tail {Tail}")]
    internal static partial void ConstraintIndexCatchUpAbandoned(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintName constraint, EventSequenceNumber boundary, EventSequenceNumber watermark, EventSequenceNumber tail);

    [LoggerMessage(Level = LogLevel.Error, Message = "Constraint {Constraint} on {Sequence} settled poison event {Position} after five identical non-transient failures; reindex after fixing the cause")]
    internal static partial void ConstraintIndexPoisonEvent(this ILogger<EventSequence> logger, EventSequenceKey sequence, ConstraintName constraint, EventSequenceNumber position, Exception exception);

    [LoggerMessage(Level = LogLevel.Debug, Message = "Dropped the state snapshot of event sequence {Sequence} because its namespace is no longer the incarnation the activation was loaded in")]
    internal static partial void DroppedSnapshotOfRetiredNamespaceActivation(this ILogger<EventSequence> logger, EventSequenceKey sequence);

    [LoggerMessage(Level = LogLevel.Warning, Message = "An earlier state snapshot for event sequence {Sequence} was not persisted")]
    internal static partial void EventSequenceSnapshotNotPersisted(this ILogger<EventSequence> logger, EventSequenceKey sequence, Exception exception);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Constraint indexes on {Sequence} were repaired but the snapshot at watermark {Watermark} was not persisted")]
    internal static partial void ConstraintIndexRepairSnapshotNotPersisted(this ILogger<EventSequence> logger, EventSequenceKey sequence, EventSequenceNumber watermark, Exception exception);

    [LoggerMessage(Level = LogLevel.Error, Message = "Constraint index repair failed on {Sequence}, watermark {Watermark}, exclusive tail {Tail}")]
    internal static partial void ConstraintIndexRepairFailed(this ILogger<EventSequence> logger, EventSequenceKey sequence, EventSequenceNumber watermark, EventSequenceNumber tail, Exception exception);
}
