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
    /// Nothing was written because the store holding encryption key erasure fences did not answer. Retry unchanged after a delay.
    /// </summary>
    public static readonly AppendError EncryptionKeyFenceUnavailable = nameof(EncryptionKeyFenceUnavailable);

    /// <summary>
    /// The event or batch may have committed, but its outcome could not be confirmed.
    /// Reconcile using the attempt's correlation id before retrying, or retry an idempotent append with the same key.
    /// </summary>
    public static readonly AppendError AppendOutcomeUnknown = nameof(AppendOutcomeUnknown);

    /// <summary>
    /// A scheduled append the append carried replaces a schedule that is being delivered right now. Nothing was appended or scheduled; retry the append.
    /// </summary>
    public static readonly AppendError SchedulesDelivering = nameof(SchedulesDelivering);

    /// <summary>
    /// A scheduled append the append carried was refused. Nothing was appended or scheduled; the errors say why.
    /// </summary>
    public static readonly AppendError SchedulesRefused = nameof(SchedulesRefused);

    /// <summary>
    /// The append carries scheduled appends and the kernel cannot commit them with its events. Nothing was appended or scheduled.
    /// </summary>
    public static readonly AppendError SchedulesNotSupported = nameof(SchedulesNotSupported);

    /// <summary>
    /// Sequence numbers kept colliding after ten attempts. Nothing was written. Retry the append;
    /// if collisions persist, check for another writer on the sequence, such as an import or duplicate grain activation.
    /// </summary>
    public static readonly AppendError SequenceNumberCollisionsPersisted = nameof(SequenceNumberCollisionsPersisted);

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
