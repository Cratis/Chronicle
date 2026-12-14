// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents methods for converting the violation types an append outcome carries to their contract
/// representations. The generator produces the surrounding <c language="csharp">AppendResult</c>/<c language="csharp">AppendManyResult</c> mapping
/// itself from their public properties; these are the element conversions it cannot derive on its own.
/// </summary>
internal static class AppendResultConverters
{
    /// <summary>
    /// Converts a <see cref="ConstraintViolation"/> to its <see cref="Contracts.Events.Constraints.ConstraintViolation"/> representation.
    /// </summary>
    /// <param name="violation">The <see cref="ConstraintViolation"/> to convert.</param>
    /// <returns>The converted <see cref="Contracts.Events.Constraints.ConstraintViolation"/>.</returns>
    public static Contracts.Events.Constraints.ConstraintViolation ToContract(this ConstraintViolation violation) =>
        new()
        {
            EventTypeId = violation.EventTypeId,
            SequenceNumber = violation.SequenceNumber,
            ConstraintType = (Contracts.Events.Constraints.ConstraintType)violation.ConstraintType,
            ConstraintName = violation.ConstraintName,
            Message = violation.Message,
            Details = violation.Details
        };

    /// <summary>
    /// Converts what happened to a scheduled append to its <see cref="Contracts.ScheduledAppends.ScheduleAppendResult"/> representation.
    /// </summary>
    /// <param name="result">The <see cref="ScheduledAppends.ScheduleAppendResult"/> to convert.</param>
    /// <returns>The converted <see cref="Contracts.ScheduledAppends.ScheduleAppendResult"/>.</returns>
    public static Contracts.ScheduledAppends.ScheduleAppendResult ToContract(this ScheduledAppends.ScheduleAppendResult result) =>
        new()
        {
            Status = (Contracts.ScheduledAppends.ScheduleAppendStatus)(int)result.Status,
            Revision = result.Revision,
            Errors = result.Errors.ToList()
        };

    /// <summary>
    /// Converts a <see cref="ConcurrencyViolation"/> to its <see cref="Contracts.EventSequences.Concurrency.ConcurrencyViolation"/> representation.
    /// </summary>
    /// <param name="violation">The <see cref="ConcurrencyViolation"/> to convert.</param>
    /// <returns>The converted <see cref="Contracts.EventSequences.Concurrency.ConcurrencyViolation"/>.</returns>
    public static Contracts.EventSequences.Concurrency.ConcurrencyViolation ToContract(this ConcurrencyViolation violation)
    {
        Contracts.Sequences.ConcurrencyScope? scope = null;
        if (violation.Scope is { } violationScope)
        {
            scope = new()
            {
                SequenceNumber = violationScope.SequenceNumber,
                EventSourceId = violationScope.EventSourceId,
                EventStreamType = violationScope.EventStreamType,
                EventStreamId = violationScope.EventStreamId,
                EventSourceType = violationScope.EventSourceType,
                EventTypes = violationScope.EventTypes?.Select(_ => new Contracts.Sequences.EventType { Id = _.Id, Generation = _.Generation, Tombstone = _.Tombstone }).ToList(),
                ExpectsNoMatchingEvent = violationScope.ExpectsNoMatchingEvent
            };
        }

        return new()
        {
            EventSourceId = violation.EventSourceId,
            ExpectedSequenceNumber = violation.ExpectedSequenceNumber,
            ActualSequenceNumber = violation.ActualSequenceNumber,
            ConflictingEventTypeId = violation.ConflictingEventTypeId?.Value,
            ConflictingSequenceNumber = violation.ConflictingSequenceNumber?.Value,
            ScopeIndex = violation.ScopeIndex,
            Scope = scope
        };
    }

    /// <summary>
    /// Converts an <see cref="IdempotencyKeyConflict"/> to its <see cref="Contracts.Sequences.IdempotencyKeyConflict"/> representation.
    /// </summary>
    /// <param name="conflict">The <see cref="IdempotencyKeyConflict"/> to convert.</param>
    /// <returns>The converted <see cref="Contracts.Sequences.IdempotencyKeyConflict"/>.</returns>
    public static Contracts.Sequences.IdempotencyKeyConflict ToContract(this IdempotencyKeyConflict conflict) =>
        new()
        {
            Key = conflict.Key,
            ExistingSequenceNumber = conflict.ExistingSequenceNumber,
            StoredEventTypeId = conflict.StoredEventTypeId,
            StoredEventTypeGeneration = conflict.StoredEventTypeGeneration,
            RequestedGeneration = conflict.RequestedGeneration,
            Reason = (Contracts.EventSequences.IdempotencyConflictReason)conflict.Reason
        };
}
