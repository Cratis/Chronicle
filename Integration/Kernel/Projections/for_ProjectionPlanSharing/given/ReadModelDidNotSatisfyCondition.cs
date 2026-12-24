// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Kernel.Integration.Projections.for_ProjectionPlanSharing.given;

/// <summary>
/// The exception that is thrown when the order in a namespace does not satisfy the awaited condition within the deadline.
/// </summary>
/// <param name="namespace">The namespace that was read.</param>
/// <param name="orderId">The order that was read.</param>
/// <param name="appendedSequenceNumber">The sequence number of the append the wait followed, or null when it followed no single append.</param>
/// <param name="lastSeen">The last read model seen, if any.</param>
/// <param name="projection">A description of the projection observer in the namespace.</param>
/// <param name="innerException">The last failure from reading the read model, if any.</param>
public class ReadModelDidNotSatisfyCondition(string @namespace, string orderId, EventSequenceNumber? appendedSequenceNumber, SharedOrder? lastSeen, string projection, Exception? innerException)
    : Exception(
        $"Order '{orderId}' in namespace '{@namespace}' did not satisfy the condition in time. " +
        $"Awaited append: {(appendedSequenceNumber is null ? "none" : $"sequence number {appendedSequenceNumber.Value}")}. " +
        $"Last seen: {Describe(lastSeen)}. Projection: {projection}.",
        innerException)
{
    /// <summary>
    /// The number of lines a message describes at most, so that a large read model cannot produce a large message.
    /// </summary>
    public const int MaxLinesDescribed = 20;

    static string Describe(SharedOrder? lastSeen)
    {
        if (lastSeen is null) return "never read";

        var lines = lastSeen.Lines?.ToArray() ?? [];
        var described = lines.Take(MaxLinesDescribed).ToArray();
        var bounded = lastSeen.Lines is null ? lastSeen : lastSeen with { Lines = described };
        var skus = string.Join(", ", described.Select(line => line.Sku));
        var truncation = lines.Length > described.Length ? $" (first {described.Length} of {lines.Length})" : string.Empty;
        return $"{System.Text.Json.JsonSerializer.Serialize(bounded)}. Lines last seen: {lines.Length}, SKUs: [{skus}]{truncation}";
    }
}
