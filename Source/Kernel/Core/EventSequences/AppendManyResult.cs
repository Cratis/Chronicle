// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents the result of an append many operation.
/// </summary>
[GenerateSerializer]
[Alias("Cratis.Chronicle.EventSequences.AppendManyResult")]
public class AppendManyResult
{
    /// <summary>
    /// Gets the <see cref="CorrelationId"/> for the operation.
    /// </summary>
    [Id(0)]
    public CorrelationId CorrelationId { get; init; } = CorrelationId.NotSet;

    /// <summary>
    /// Gets the sequence numbers of the events that were appended, if successful. In the same sequence as the events were provided.
    /// </summary>
    [Id(1)]
    public IEnumerable<EventSequenceNumber> SequenceNumbers { get; init; } = [];

    /// <summary>
    /// Gets the immutable receipt when this append settles an occurrence effect.
    /// </summary>
    [Id(2)]
    public Occurrences.EffectReceiptDetails? EffectReceipt { get; init; }

    /// <summary>
    /// Gets whether the effect was already durable before this attempt.
    /// </summary>
    [Id(3)]
    public bool EffectAlreadyRecorded { get; init; }

    /// <summary>
    /// Gets a value indicating whether the operation was successful.
    /// </summary>
    public bool IsSuccess => !HasConstraintViolations && !HasConcurrencyViolations && !HasErrors;

    /// <summary>
    /// Gets whether or not there are any violations that occurred.
    /// </summary>
    public bool HasConstraintViolations => ConstraintViolations.Any();

    /// <summary>
    /// Gets whether or not there are any concurrency violations that occurred.
    /// </summary>
    public bool HasConcurrencyViolations => ConcurrencyViolations.Any();

    /// <summary>
    /// Gets whether or not there are any errors that occurred.
    /// </summary>
    public bool HasErrors => Errors.Any();

    /// <summary>
    /// Gets whether the attempt was refused solely because of an unavailable constraint index, persistent sequence number collisions, or an ongoing merge into an event source.
    /// </summary>
    public bool IsRetryable => !HasConstraintViolations && !HasConcurrencyViolations && HasErrors &&
        Errors.All(error => error == AppendError.ConstraintIndexUnavailable || error == AppendError.SequenceNumberCollisionsPersisted || error == AppendError.EventSourceIsBeingMerged);

    /// <summary>
    /// Gets the suggested delay before retrying a retryable refusal, otherwise null.
    /// </summary>
    public TimeSpan? RetryAfter => IsRetryable ? TimeSpan.FromSeconds(1) : null;

    /// <summary>
    /// Gets a value indicating whether the concurrency check was actually performed for every scope the append carried.
    /// </summary>
    /// <remarks>
    /// False means at least one event source in the batch had nothing compared against the event store - either the
    /// append carried no scopes at all, one of them asked for no check (<c language="csharp">ConcurrencyScope.None</c>), or one
    /// declared a scope the kernel cannot validate (an incomplete scope) and that check was skipped. A skipped check
    /// looks from the outside exactly like a passing one, which is why the outcome says which it was.
    /// </remarks>
    [Id(4)]
    public bool ConcurrencyCheckPerformed { get; init; }

    /// <summary>
    /// Gets any violations that occurred during the operation.
    /// </summary>
    [Id(5)]
    public IEnumerable<ConstraintViolation> ConstraintViolations { get; init; } = [];

    /// <summary>
    /// Gets any exception messages that might have occurred.
    /// </summary>
    [Id(6)]
    public IEnumerable<AppendError> Errors { get; init; } = [];

    /// <summary>
    /// Gets any concurrency violations <see cref="ConcurrencyViolation"/>.
    /// </summary>
    [Id(7)]
    public IEnumerable<ConcurrencyViolation> ConcurrencyViolations { get; init; } = [];

    /// <summary>
    /// Gets what happened to each scheduled append the append carried, in the order they were given.
    /// </summary>
    [Id(8)]
    public IEnumerable<ScheduledAppends.ScheduleAppendResult> Schedules { get; init; } = [];

    /// <summary>
    /// Gets whether the batch was refused because an event has personal data for a subject whose encryption key was
    /// deleted, and no new key is allowed for that subject. Nothing was written.
    /// </summary>
    /// <remarks>
    /// Internal, because the gRPC contract is generated from the public members and clients do not get this flag.
    /// </remarks>
    [Id(9)]
    internal bool RefusedByErasedKey { get; init; }

    /// <summary>
    /// Create a successful result.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="sequenceNumbers">Collection of <see cref="EventSequenceNumber"/> to report.</param>
    /// <returns>A new <see cref="AppendResult"/> instance.</returns>
    public static AppendManyResult Success(CorrelationId correlationId, IEnumerable<EventSequenceNumber> sequenceNumbers) => new()
    {
        CorrelationId = correlationId,
        SequenceNumbers = sequenceNumbers.ToImmutableList()
    };

    /// <summary>
    /// Create a failed result with constraint violations.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="violations">Constraint violations.</param>
    /// <returns>A new failed <see cref="AppendResult"/> instance.</returns>
    public static AppendManyResult Failed(CorrelationId correlationId, IEnumerable<ConstraintViolation> violations) => new()
    {
        CorrelationId = correlationId,
        ConstraintViolations = violations.ToImmutableList()
    };

    /// <summary>
    /// Create a failed result with constraint violations.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="violations">Concurrency violations.</param>
    /// <returns>A new failed <see cref="AppendResult"/> instance.</returns>
    public static AppendManyResult Failed(CorrelationId correlationId, IEnumerable<ConcurrencyViolation> violations) => new()
    {
        CorrelationId = correlationId,
        ConcurrencyViolations = violations
    };

    /// <summary>
    /// Create a failed result with one or more append errors.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="errors">Append errors.</param>
    /// <returns>A new failed <see cref="AppendManyResult"/> instance.</returns>
    internal static AppendManyResult Failed(CorrelationId correlationId, IEnumerable<AppendError> errors) => new()
    {
        CorrelationId = correlationId,
        Errors = errors
    };

    /// <summary>
    /// Create a copy of this result that reports whether the concurrency check was performed.
    /// </summary>
    /// <param name="performed">Whether the concurrency check was performed for every scope.</param>
    /// <returns>A copy of this <see cref="AppendManyResult"/> reporting <paramref name="performed"/>.</returns>
    internal AppendManyResult ReportingConcurrencyCheck(bool performed) => new()
    {
        CorrelationId = CorrelationId,
        SequenceNumbers = SequenceNumbers,
        ConstraintViolations = ConstraintViolations,
        Errors = Errors,
        ConcurrencyViolations = ConcurrencyViolations,
        ConcurrencyCheckPerformed = performed,
        EffectReceipt = EffectReceipt,
        EffectAlreadyRecorded = EffectAlreadyRecorded,
        Schedules = Schedules,
        RefusedByErasedKey = RefusedByErasedKey
    };
}
