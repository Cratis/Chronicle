// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Chronicle.Identities;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents the context in which an event exists in - typically what it was appended with.
/// </summary>
/// <param name="EventType">The <see cref="EventType"/> of the event.</param>
/// <param name="EventSourceType">The <see cref="EventSourceType"/>.</param>
/// <param name="EventSourceId">The <see cref="EventSourceId"/>.</param>
/// <param name="EventStreamType">The <see cref="EventStreamType"/>.</param>
/// <param name="EventStreamId">The <see cref="EventStreamId"/>.</param>
/// <param name="SequenceNumber">The <see cref="EventSequenceNumber"/> of the event as persisted in the event sequence.</param>
/// <param name="Occurred"><see cref="DateTimeOffset">When</see> it occurred.</param>
/// <param name="EventStore">The <see cref="EventStoreName"/> the event belongs to.</param>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/> the event belongs to.</param>
/// <param name="CorrelationId">The <see cref="CorrelationId"/> for the event.</param>
/// <param name="Causation">A collection of <see cref="Causation"/> for what caused the event.</param>
/// <param name="CausedBy">A collection of Identities that caused the event.</param>
/// <param name="Tags">The tags associated with the event.</param>
/// <param name="Hash">The <see cref="EventHash"/> of the event content.</param>
/// <param name="ObservationState">Holds the state relevant for the observer observing.</param>
/// <param name="Subject">The <see cref="Subject"/> identifying the compliance target for this event. Always set — defaults to the <see cref="EventSourceId"/> value when no explicit subject is provided.</param>
public record EventContext(
    EventType EventType,
    EventSourceType EventSourceType,
    EventSourceId EventSourceId,
    EventStreamType EventStreamType,
    EventStreamId EventStreamId,
    EventSequenceNumber SequenceNumber,
    DateTimeOffset Occurred,
    EventStoreName EventStore,
    EventStoreNamespaceName Namespace,
    CorrelationId CorrelationId,
    IEnumerable<Causation> Causation,
    Identity CausedBy,
    IEnumerable<Tag> Tags,
    EventHash Hash,
    EventObservationState ObservationState = EventObservationState.Initial,
    Subject Subject = default!)
{
    /// <summary>
    /// Creates an 'empty' <see cref="EventContext"/> with the event source id set to empty and all properties default.
    /// </summary>
    /// <returns>A new <see cref="EventContext"/>.</returns>
    public static readonly EventContext Empty = From(
        EventStoreName.NotSet,
        EventStoreNamespaceName.NotSet,
        EventType.Unknown,
        EventSourceType.Default,
        Guid.Empty,
        EventStreamType.All,
        EventStreamId.Default,
        EventSequenceNumber.Unavailable,
        CorrelationId.NotSet);

    /// <summary>
    /// Gets the name of the registered event source definition the event was appended through.
    /// <see cref="EventSourceName.NotSet"/> when it was not appended through a definition, including events stored before event sources existed.
    /// </summary>
    /// <remarks>
    /// Declared outside the primary constructor so existing positional construction and deconstruction shapes remain compatible.
    /// </remarks>
    public EventSourceName EventSource
    {
        get;
        init => field = value ?? EventSourceName.NotSet;
    } = EventSourceName.NotSet;

    /// <summary>
    /// Gets the <see cref="EventSequenceNumber"/> of the event this event compensates for, or null when the event is not a compensation.
    /// </summary>
    /// <remarks>
    /// Declared outside the primary constructor so existing positional construction and deconstruction shapes remain compatible.
    /// </remarks>
    public EventSequenceNumber? CompensationFor { get; init; }

    /// <summary>
    /// Gets confirmed erased paths in current released content, using dotted members and bracketed indices.
    /// Empty is not proof of no erasure. Original, revision and generational content are not covered.
    /// </summary>
    public IReadOnlyList<string> ErasedProperties
    {
        get;
        init => field = value is null || value.Count == 0 ? Array.Empty<string>() : Array.AsReadOnly(value.ToArray());
    } = [];

    /// <summary>
    /// Gets the generation the event was appended in, or null when unknown.
    /// </summary>
    public EventTypeGeneration? AppendedGeneration { get; init; }

    /// <summary>
    /// Gets the rehearsal the event belongs to, or <see langword="null"/> for production.
    /// </summary>
    public Branches.RehearsalName? Rehearsal { get; init; }

    /// <summary>
    /// Gets the branch the event belongs to, or <see langword="null"/> when it is not in a branch.
    /// </summary>
    public Branches.BranchReference? Branch { get; init; }

    /// <summary>
    /// Gets the structured named tags associated with the event.
    /// </summary>
    /// <exception cref="InvalidNamedTag">The supplied collection contains a null named tag.</exception>
    public IEnumerable<NamedTag> NamedTags
    {
        get;
        init
        {
            if (value is null)
            {
                field = [];
                return;
            }

            var snapshot = value.ToArray();
            if (snapshot.Any(tag => tag is null))
            {
                throw new InvalidNamedTag();
            }

            field = snapshot.Length == 0 ? Array.Empty<NamedTag>() : Array.AsReadOnly(snapshot);
        }
    } = [];

    /// <summary>
    /// Gets a value indicating whether the subject is the event source id (no explicit <see cref="Subject"/> was set, or <see cref="Subject"/> equals <see cref="EventSourceId"/>).
    /// </summary>
    public bool SubjectIsEventSourceId => !Subject.IsSet || Subject.Value == EventSourceId.Value;

    /// <summary>
    /// Creates a new <see cref="EventContext"/> from <see cref="EventSourceId"/> and other optional parameters.
    /// </summary>
    /// <param name="eventStore"><see cref="EventStoreName"/> the context is for.</param>
    /// <param name="namespace"><see cref="EventStoreNamespaceName"/> the context is for.</param>
    /// <param name="eventType"><see cref="EventType"/> to create from.</param>
    /// <param name="eventSourceType"><see cref="EventSourceType"/> to create from.</param>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to create from.</param>
    /// <param name="eventStreamType"><see cref="EventStreamType"/> to create from.</param>
    /// <param name="eventStreamId"><see cref="EventStreamId"/> to create from.</param>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the event as persisted in the event sequence.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="occurred">Optional occurrence time. Defaults to <see cref="DateTimeOffset.UtcNow"/> when omitted.</param>
    /// <returns>A new <see cref="EventContext"/>.</returns>
    public static EventContext From(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        EventType eventType,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventSequenceNumber sequenceNumber,
        CorrelationId correlationId,
        DateTimeOffset? occurred = default)
    {
        return new(
            eventType,
            eventSourceType,
            eventSourceId,
            eventStreamType,
            eventStreamId,
            sequenceNumber,
            occurred ?? DateTimeOffset.UtcNow,
            eventStore,
            @namespace,
            correlationId,
            [],
            Identity.NotSet,
            [],
            EventHash.NotSet,
            Subject: new Subject(eventSourceId.Value));
    }

    /// <summary>
    /// Creates an empty <see cref="EventContext"/> for a specific <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to create for.</param>
    /// <returns>A new <see cref="EventContext"/>.</returns>
    public static EventContext EmptyWithEventSourceId(EventSourceId eventSourceId) => For(eventSourceId);

    /// <summary>
    /// Creates a context for an event source without requiring event store or event type metadata.
    /// </summary>
    /// <param name="eventSourceId">The event source for the context.</param>
    /// <param name="occurred">The occurrence time. Defaults to <see cref="DateTimeOffset.UtcNow"/>.</param>
    /// <param name="sequenceNumber">The sequence position. Defaults to <see cref="EventSequenceNumber.Unavailable"/>.</param>
    /// <returns>A new <see cref="EventContext"/>.</returns>
    public static EventContext For(EventSourceId eventSourceId, DateTimeOffset? occurred = null, EventSequenceNumber? sequenceNumber = null) =>
        From(
            EventStoreName.NotSet,
            EventStoreNamespaceName.NotSet,
            EventType.Unknown,
            EventSourceType.Default,
            eventSourceId,
            EventStreamType.All,
            EventStreamId.Default,
            sequenceNumber ?? EventSequenceNumber.Unavailable,
            CorrelationId.NotSet,
            occurred);

    /// <summary>
    /// Creates a copy of the context object with the new desired state.
    /// </summary>
    /// <param name="desiredState">The desired state.</param>
    /// <returns>A new copy with the desired state set.</returns>
    public EventContext WithState(EventObservationState desiredState) =>
        this with { ObservationState = desiredState };
}
