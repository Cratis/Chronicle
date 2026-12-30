// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents what every call a sink makes to an external service carries along.
/// </summary>
/// <param name="EventStore">The <see cref="EventStoreName"/> the call is made for; the destination policy of the event store applies.</param>
/// <param name="IdempotencyKey">The stable idempotency key of the write: the same write always has the same key, also when it is sent again by a replay.</param>
/// <param name="CorrelationId">The correlation id of the event that caused the call.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/> the call is made for; a secret stored for the namespace takes precedence over one stored for the event store or globally.</param>
public record ExternalServiceCall(EventStoreName EventStore, string IdempotencyKey, string CorrelationId, EventStoreNamespaceName? Namespace = null)
{
    /// <summary>
    /// The name of the HTTP header, and the lower-case name of the gRPC metadata entry, carrying the idempotency key.
    /// </summary>
    public const string IdempotencyHeader = "Idempotency-Key";

    /// <summary>
    /// The name of the HTTP header, and the lower-case name of the gRPC metadata entry, carrying the correlation id.
    /// </summary>
    public const string CorrelationHeader = "X-Correlation-Id";
}
