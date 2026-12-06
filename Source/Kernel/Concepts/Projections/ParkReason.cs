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
    /// Implicitly convert from <see cref="string"/> to <see cref="ParkReason"/>.
    /// </summary>
    /// <param name="value">The <see cref="string"/> value.</param>
    public static implicit operator ParkReason(string value) => new(value);
}
