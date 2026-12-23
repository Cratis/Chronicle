// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Kernel.Integration.Projections.for_ProjectionPlanSharing.given;

/// <summary>
/// The exception that is thrown when the order in a namespace does not satisfy the awaited condition within the deadline.
/// </summary>
/// <param name="namespace">The namespace that was read.</param>
/// <param name="orderId">The order that was read.</param>
/// <param name="lastSeen">The last read model seen, if any.</param>
/// <param name="projection">A description of the projection observer in the namespace.</param>
/// <param name="innerException">The last failure from reading the read model, if any.</param>
public class ReadModelDidNotSatisfyCondition(string @namespace, string orderId, SharedOrder? lastSeen, string projection, Exception? innerException)
    : Exception(
        $"Order '{orderId}' in namespace '{@namespace}' did not satisfy the condition in time. " +
        $"Last seen: {(lastSeen is null ? "never read" : System.Text.Json.JsonSerializer.Serialize(lastSeen))}. Projection: {projection}.",
        innerException);
