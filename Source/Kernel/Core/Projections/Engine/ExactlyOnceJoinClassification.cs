// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Projections.Definitions;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Recognizes root joins whose changes for one incoming event can be saved as one partition-keyed cycle.
/// </summary>
internal static class ExactlyOnceJoinClassification
{
    /// <summary>
    /// Determines whether the projection can use a partition ledger for its join writes.
    /// </summary>
    /// <param name="definition">The projection definition.</param>
    /// <param name="eventTypes">The event types and their resolved key behavior.</param>
    /// <param name="operationTypes">The combined operations for each event type.</param>
    /// <returns>Whether the projection is eligible for exactly-once join writes.</returns>
    internal static bool IsEligible(
        ProjectionDefinition definition,
        IEnumerable<EventTypeWithKeyResolver> eventTypes,
        IReadOnlyDictionary<EventType, ProjectionOperationType> operationTypes) =>
        definition.Scope == ProjectionScope.Namespaced &&
        !definition.SubscribesToAllEvents &&
        definition.Graph is null &&
        definition.Children.Count == 0 &&
        definition.Nested is not { Count: > 0 } &&
        definition.Join.Count > 0 &&
        definition.Join.Values.All(join => string.IsNullOrEmpty(join.Key?.Value) || string.Equals(join.Key.Value, WellKnownExpressions.EventSourceId, StringComparison.Ordinal)) &&
        eventTypes.All(type => type.ResolvesToEventSourceId ||
            (operationTypes.TryGetValue(type.EventType, out var operation) && operation == ProjectionOperationType.Join));
}
