// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Serialization;

namespace Cratis.Chronicle.Concepts.Events;

/// <summary>
/// Represents an event that has been appended to an event log.
/// </summary>
/// <param name="Context">The <see cref="EventContext"/>.</param>
/// <param name="Content">The content in the form of an <see cref="ExpandoObject"/>.</param>
public record AppendedEvent(EventContext Context, ExpandoObject Content)
{
    /// <summary>
    /// Gets confirmed erased paths in the current released content, using dotted members and bracketed indices.
    /// Empty does not prove absence of erasure; revisions and generational content are not covered.
    /// </summary>
    [JsonIgnore]
    public IReadOnlyList<string> ErasedProperties { get; init; } = [];

    /// <summary>
    /// Gets the original content of the event as a JSON string, before any revisions were applied.
    /// Only populated when the event has been revised.
    /// </summary>
    public string OriginalContent { get; init; } = string.Empty;

    /// <summary>
    /// Gets the revisions applied to this event, if any.
    /// </summary>
    public IEnumerable<EventRevision> Revisions { get; init; } = [];

    /// <summary>
    /// Gets the content for each generation stored for this event.
    /// Keys are generation numbers; values are the JSON content for that generation.
    /// </summary>
    public IReadOnlyDictionary<int, string> GenerationalContent { get; init; } = new Dictionary<int, string>();

    /// <summary>
    /// Gets the durable hash for each stored generation.
    /// </summary>
    public IReadOnlyDictionary<int, EventHash> GenerationalHashes { get; init; } = new Dictionary<int, EventHash>();

    /// <summary>
    /// Gets whether this event has been revised.
    /// </summary>
    public bool IsRevised => RevisedGeneration is not null || Revisions.Any();

    /// <summary>
    /// Gets the latest revision generation when storage records revision metadata separately.
    /// </summary>
    public EventTypeGeneration? RevisedGeneration { get; init; }

    /// <summary>
    /// Gets whether public release withheld revision history, so generation compatibility cannot be inferred from its absence.
    /// </summary>
    [JsonIgnore]
    public bool HistoryWithheld { get; init; }

    /// <summary>
    /// Creates an empty <see cref="AppendedEvent"/> with no content and no context.
    /// </summary>
    /// <returns>An empty <see cref="AppendedEvent"/>.</returns>
    public static AppendedEvent Empty() => new(EventContext.Empty, new ExpandoObject());

    /// <summary>
    /// Creates an empty <see cref="AppendedEvent"/> with a specific event sequence number.
    /// </summary>
    /// <param name="eventSequenceNumber">Event sequence number it should hold.</param>
    /// <returns>An empty <see cref="AppendedEvent"/> with a specific event sequence number.</returns>
    public static AppendedEvent EmptyWithEventSequenceNumber(EventSequenceNumber eventSequenceNumber) => new(EventContext.Empty with { SequenceNumber = eventSequenceNumber }, new ExpandoObject());

    /// <summary>
    /// Creates an empty <see cref="AppendedEvent"/> with a specific event type.
    /// </summary>
    /// <param name="eventType">Type of event it should be.</param>
    /// <returns>An empty <see cref="AppendedEvent"/> with a specific event type.</returns>
    public static AppendedEvent EmptyWithEventType(EventType eventType) => new(EventContext.Empty with { EventType = eventType }, new ExpandoObject());

    /// <summary>
    /// Represents an empty <see cref="AppendedEvent"/> with a specific event type.
    /// </summary>
    /// <param name="eventType">Type of event it should be.</param>
    /// <param name="eventSequenceNumber">Event sequence number it should hold.</param>///
    /// <returns>An empty <see cref="AppendedEvent"/> with a specific event type.</returns>
    public static AppendedEvent EmptyWithEventTypeAndEventSequenceNumber(EventType eventType, EventSequenceNumber eventSequenceNumber) =>
        new(EventContext.Empty with { EventType = eventType, SequenceNumber = eventSequenceNumber }, new ExpandoObject());
}
