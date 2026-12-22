// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events.Constraints;
using Cratis.Chronicle.EventSequences.Concurrency;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents the result of an append operation.
/// </summary>
[GenerateSerializer]
[Alias("Cratis.Chronicle.EventSequences.AppendResult")]
public class AppendResult
{
    /// <summary>
    /// Gets the <see cref="CorrelationId"/> for the operation.
    /// </summary>
    [Id(0)]
    public CorrelationId CorrelationId { get; init; } = CorrelationId.NotSet;

    /// <summary>
    /// Gets the sequence number of the event that was appended, if successful.
    /// </summary>
    [Id(1)]
    public EventSequenceNumber SequenceNumber { get; init; } = EventSequenceNumber.Unavailable;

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
    /// Gets whether there are any constraint violations that occurred.
    /// </summary>
    public bool HasConstraintViolations => ConstraintViolations.Any();

    /// <summary>
    /// Gets whether there are any concurrency violations that occurred.
    /// </summary>
    public bool HasConcurrencyViolations => ConcurrencyViolation is not null;

    /// <summary>
    /// Gets whether there are any errors that occurred.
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
    /// Gets a value indicating whether the concurrency check was actually performed for the append.
    /// </summary>
    /// <remarks>
    /// False means nothing was compared against the event store - either the append asked for no check
    /// (<c language="csharp">ConcurrencyScope.None</c>), or it declared a scope that carries no expectation the kernel can validate
    /// (an incomplete scope) and the check was skipped. A skipped check looks from the outside exactly like a
    /// passing one, which is why the outcome says which it was.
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
    /// Gets or sets the concurrency violation that occurred during the operation.
    /// </summary>
    [Id(7)]
    public ConcurrencyViolation? ConcurrencyViolation { get; init; }

    /// <summary>
    /// Gets whether the append was refused because the event has personal data for a subject whose encryption key was
    /// deleted, and no new key is allowed for that subject. Nothing was written.
    /// </summary>
    /// <remarks>
    /// Internal, because the gRPC contract is generated from the public members and clients do not get this flag.
    /// </remarks>
    [Id(8)]
    internal bool RefusedByErasedKey { get; init; }

    /// <summary>
    /// Create a successful result.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="sequenceNumber"><see cref="EventSequenceNumber"/> to report.</param>
    /// <returns>A new successful <see cref="AppendResult"/> instance.</returns>
    public static AppendResult Success(CorrelationId correlationId, EventSequenceNumber sequenceNumber) => new()
    {
        CorrelationId = correlationId,
        SequenceNumber = sequenceNumber
    };

    /// <summary>
    /// Create a failed result with constraint violations.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="violations">The violations.</param>
    /// <returns>A new failed <see cref="AppendResult"/> instance.</returns>
    public static AppendResult Failed(CorrelationId correlationId, IEnumerable<ConstraintViolation> violations) => new()
    {
        CorrelationId = correlationId,
        ConstraintViolations = violations.ToList()
    };

    /// <summary>
    /// Create a failed result with concurrency violations.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="violation">The violation.</param>
    /// <returns>A new failed <see cref="AppendResult"/> instance.</returns>
    public static AppendResult Failed(CorrelationId correlationId, ConcurrencyViolation violation) => new()
    {
        CorrelationId = correlationId,
        ConcurrencyViolation = violation
    };

    /// <summary>
    /// Create a failed result with errors.
    /// </summary>
    /// <param name="correlationId"><see cref="CorrelationId"/> for the operation.</param>
    /// <param name="errors">The errors.</param>
    /// <returns>A new failed <see cref="AppendResult"/> instance.</returns>
    public static AppendResult Failed(CorrelationId correlationId, IEnumerable<AppendError> errors) => new()
    {
        CorrelationId = correlationId,
        Errors = errors.ToList()
    };

    /// <summary>
    /// Create a copy of this result that reports whether the concurrency check was performed.
    /// </summary>
    /// <param name="performed">Whether the concurrency check was performed.</param>
    /// <returns>A copy of this <see cref="AppendResult"/> reporting <paramref name="performed"/>.</returns>
    internal AppendResult ReportingConcurrencyCheck(bool performed) => new()
    {
        CorrelationId = CorrelationId,
        SequenceNumber = SequenceNumber,
        ConstraintViolations = ConstraintViolations,
        Errors = Errors,
        ConcurrencyViolation = ConcurrencyViolation,
        ConcurrencyCheckPerformed = performed,
        EffectReceipt = EffectReceipt,
        EffectAlreadyRecorded = EffectAlreadyRecorded,
        RefusedByErasedKey = RefusedByErasedKey
    };
}
