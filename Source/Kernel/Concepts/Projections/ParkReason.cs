// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents the reason a <see cref="ProjectionFuture"/> was parked.
/// </summary>
/// <param name="Value">The inner value.</param>
public record ParkReason(string Value) : ConceptAs<string>(Value)
{
    /// <summary>
    /// The retry failed and the future is older than the park age.
    /// </summary>
    public static readonly ParkReason RetryFailedAfterAge = new("retry-failed-after-age");

    /// <summary>
    /// The pending futures exceeded the cap and this was among the oldest.
    /// </summary>
    public static readonly ParkReason PendingCapExceeded = new("pending-cap-exceeded");

    /// <summary>
    /// The child path of the future does not exist in the projection.
    /// </summary>
    public static readonly ParkReason ChildPathNotFound = new("child-path-not-found");

    /// <summary>
    /// The subject of the event was erased, so everything that can identify a person was removed from the future.
    /// </summary>
    public static readonly ParkReason SubjectErased = new("subject-erased");

    /// <summary>
    /// The event could not be found again, and the future does not say whose data it holds.
    /// </summary>
    public static readonly ParkReason SubjectUnknown = new("subject-unknown");

    /// <summary>
    /// The event could not be found again, so the future still holds its content instead of a reference.
    /// </summary>
    public static readonly ParkReason ReferenceNotEstablished = new("reference-not-established");

    /// <summary>
    /// The projection reads another event sequence than the one the future refers to.
    /// </summary>
    public static readonly ParkReason EventSequenceChanged = new("event-sequence-changed");

    /// <summary>
    /// The event the future refers to is not in the event sequence, or another event is stored in its place.
    /// </summary>
    public static readonly ParkReason EventNotFound = new("event-not-found");

    /// <summary>
    /// The projection does not supply the parent and child keys of the event.
    /// </summary>
    public static readonly ParkReason RoutingInputsNotFound = new("routing-inputs-not-found");

    /// <summary>
    /// Implicitly convert from <see cref="string"/> to <see cref="ParkReason"/>.
    /// </summary>
    /// <param name="value">The <see cref="string"/> value.</param>
    public static implicit operator ParkReason(string value) => new(value);
}
