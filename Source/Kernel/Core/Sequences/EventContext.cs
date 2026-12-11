// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents the context in which an event exists - typically what it was appended with.
/// </summary>
/// <param name="EventType">The type of the event.</param>
/// <param name="EventSourceType">The type of the event source.</param>
/// <param name="EventSourceId">The id of the event source.</param>
/// <param name="SequenceNumber">The sequence number of the event as persisted in the event sequence.</param>
/// <param name="EventStreamType">The type of the event stream.</param>
/// <param name="EventStreamId">The id of the event stream.</param>
/// <param name="Occurred">When the event occurred.</param>
/// <param name="CorrelationId">The correlation id for the event.</param>
/// <param name="Causation">A collection of causation for what caused the event.</param>
/// <param name="CausedBy">A collection of Identities that caused the event.</param>
/// <param name="Tags">A collection of tags associated with the event.</param>
/// <param name="Hash">The hash of the event's content.</param>
/// <param name="ObservationState">The state relevant for the observer observing the event.</param>
public record EventContext(
    EventType EventType,
    string EventSourceType,
    string EventSourceId,
    ulong SequenceNumber,
    string EventStreamType,
    string EventStreamId,
    DateTimeOffset Occurred,
    Guid CorrelationId,
    IEnumerable<Causation> Causation,
    Identity CausedBy,
    IEnumerable<string> Tags,
    EventHash Hash,
    EventObservationState ObservationState)
{
    /// <summary>
    /// Gets the subject the event is about - the compliance identity. Defaults to the event source id when no
    /// explicit subject was appended.
    /// </summary>
    /// <remarks>
    /// Declared in the body rather than on the primary constructor so the existing constructor and deconstruction
    /// shape stay exactly as they were.
    /// </remarks>
    public string Subject { get; init; } = string.Empty;

    /// <summary>
    /// Gets the structured named tags associated with this event.
    /// </summary>
    public IEnumerable<NamedTag> NamedTags { get; init; } = [];

    /// <summary>
    /// Gets the name of the registered event source definition the event was appended through. Empty when it was not.
    /// </summary>
    public string EventSource { get; init; } = string.Empty;

    /// <summary>
    /// Gets the sequence number of the event this event compensates for. Null when the event is not a compensation.
    /// </summary>
    public ulong? CompensationFor { get; init; }

    /// <summary>
    /// Gets the rehearsal the event belongs to. Empty for production.
    /// </summary>
    public string Rehearsal { get; init; } = string.Empty;

    /// <summary>
    /// Gets the name of the branch the event belongs to. Empty when it is not in a branch.
    /// </summary>
    public string BranchName { get; init; } = string.Empty;

    /// <summary>
    /// Gets the identifier of the branch the event belongs to. Empty when it is not in a branch.
    /// </summary>
    public string BranchId { get; init; } = string.Empty;
}
