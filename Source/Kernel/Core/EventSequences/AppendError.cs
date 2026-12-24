// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents the concept of an error that can occur during appending of events.
/// </summary>@
/// <param name="Value">Actual value.</param>
public record AppendError(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// Represents the identifier for an unknown event type.
    /// </summary>
    public static readonly AppendError Unknown = string.Empty;

    /// <summary>
    /// Nothing was written. A merge into this event source is in progress; retry the append.
    /// </summary>
    public static readonly AppendError EventSourceIsBeingMerged = nameof(EventSourceIsBeingMerged);

    /// <summary>
    /// Nothing was written because the merge no longer holds a fence for the batch's event sources.
    /// </summary>
    public static readonly AppendError MergeFenceLost = nameof(MergeFenceLost);

    /// <summary>
    /// Represents the error for appending a private event type to the outbox, which only accepts public event types.
    /// </summary>
    public static readonly AppendError PrivateEventTypeCannotBeAppendedToOutbox = nameof(PrivateEventTypeCannotBeAppendedToOutbox);

    /// <summary>
    /// Represents the error for appending a public event type to the event log, where public events are produced from private ones rather than appended as facts.
    /// </summary>
    public static readonly AppendError PublicEventTypeCannotBeAppendedToEventLog = nameof(PublicEventTypeCannotBeAppendedToEventLog);

    /// <summary>
    /// Represents the error for a publication identity that was reused for a different immutable intent.
    /// </summary>
    public static readonly AppendError EventPublicationConflict = nameof(EventPublicationConflict);

    /// <summary>
    /// Nothing was stored because a governing constraint index needs repair. Retry unchanged after a delay.
    /// </summary>
    public static readonly AppendError ConstraintIndexUnavailable = nameof(ConstraintIndexUnavailable);

    /// <summary>
    /// Nothing was written because the store holding encryption key erasure fences did not answer. Retry unchanged after a delay.
    /// </summary>
    public static readonly AppendError EncryptionKeyFenceUnavailable = nameof(EncryptionKeyFenceUnavailable);

    /// <summary>
    /// The events may or may not be stored. Do not retry blindly: read the event source's events and look
    /// for the attempt's correlation id; append again only if absent. With keyed appends, retry with the same key.
    /// </summary>
    public static readonly AppendError AppendOutcomeUnknown = nameof(AppendOutcomeUnknown);

    /// <summary>
    /// Sequence numbers kept colliding after ten attempts. Nothing was written. Retry the append;
    /// if collisions persist, check for another writer on the sequence, such as an import or duplicate grain activation.
    /// </summary>
    public static readonly AppendError SequenceNumberCollisionsPersisted = nameof(SequenceNumberCollisionsPersisted);

    /// <summary>
    /// Represents a retryable effect receipt write whose outcome could not be settled by lookup.
    /// </summary>
    public static readonly AppendError EffectReceiptUnsettled = nameof(EffectReceiptUnsettled);

    /// <summary>
    /// A scheduled append the append carried replaces a schedule that is being delivered right now. Nothing was appended or scheduled; retry the append.
    /// </summary>
    public static readonly AppendError SchedulesDelivering = nameof(SchedulesDelivering);

    /// <summary>
    /// A scheduled append the append carried was refused. Nothing was appended or scheduled; the results say why.
    /// </summary>
    public static readonly AppendError SchedulesRefused = nameof(SchedulesRefused);

    /// <summary>
    /// The append carries scheduled appends and cannot commit them with its events.
    /// </summary>
    public static readonly AppendError SchedulesNotSupported = nameof(SchedulesNotSupported);

    /// <summary>
    /// A batch without idempotency keys that storage reported as not committed, twice. Nothing was written; it may be retried.
    /// </summary>
    public static readonly AppendError BatchNotCommittedAfterRetry = "The batch could not be committed after one retry. Nothing was written. Retry the append.";

    /// <summary>
    /// The event being compensated for does not exist in the event sequence.
    /// </summary>
    public static readonly AppendError CompensatedEventNotFound = nameof(CompensatedEventNotFound);

    /// <summary>
    /// The event type used for the compensation is not declared as a compensation for the type of the event being compensated.
    /// </summary>
    public static readonly AppendError EventTypeDoesNotCompensateEventType = nameof(EventTypeDoesNotCompensateEventType);

    /// <summary>
    /// Implicitly convert from string to <see cref="AppendError"/>.
    /// </summary>
    /// <param name="id">String to convert from.</param>
    public static implicit operator AppendError(string id) => new(id);
}
