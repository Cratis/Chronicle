// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A generated event with the fields used by the event log indexes.
/// </summary>
/// <param name="Namespace">The namespace containing the event.</param>
/// <param name="Position">The zero-based position within the namespace.</param>
/// <param name="EventTypeId">The event type ID.</param>
/// <param name="EventTypeGeneration">The event type generation.</param>
/// <param name="EventSourceType">The source type, or its default.</param>
/// <param name="EventSourceId">The entity ID.</param>
/// <param name="EventStreamType">The stream type, or its default.</param>
/// <param name="EventStreamId">The stream ID, or its default.</param>
/// <param name="Tags">The event tags in draw order.</param>
/// <param name="NamedTags">The named tags in draw order.</param>
/// <param name="Subject">The entity subject, where applicable.</param>
/// <param name="CorrelationId">The correlation shared by a burst of events.</param>
/// <param name="Occurred">The time the event occurred.</param>
/// <param name="Content">The ASCII JSON event payload.</param>
/// <param name="EventSequenceId">The sequence ID, which defaults to the event log.</param>
public sealed record ShapeEvent(
    string Namespace,
    ulong Position,
    string EventTypeId,
    uint EventTypeGeneration,
    string EventSourceType,
    string EventSourceId,
    string EventStreamType,
    string EventStreamId,
    IReadOnlyList<string> Tags,
    IReadOnlyList<ShapeNamedTag> NamedTags,
    string? Subject,
    Guid CorrelationId,
    DateTimeOffset Occurred,
    string Content,
    string EventSequenceId = "event-log");
