// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Defines a storage provider for the event sequence.
/// </summary>
public interface IEventSequenceStorage
{
    /// <summary>
    /// Gets whether reads reliably identify revisions, including revisions of another generation.
    /// </summary>
    /// <remarks>Verification must fail closed when historical revisions cannot be ruled out.</remarks>
    bool SupportsRevisionTracking => false;

    /// <summary>
    /// Renders content through this backend's append serialization without writing an event.
    /// </summary>
    /// <param name="content">The schema-converted, protected append content.</param>
    /// <param name="schema">The generation schema.</param>
    /// <returns>The JSON exposed by a storage read, or null if the backend cannot provide it.</returns>
    string? SerializeContentForVerification(ExpandoObject content, JsonSchema schema) => null;

    /// <summary>
    /// Ensure any required indexes exist on the event sequence collection.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task EnsureIndexes();

    /// <summary>
    /// Get the state of an event sequence.
    /// </summary>
    /// <returns><see cref="EventSequenceState"/> for the event sequence.</returns>
    Task<EventSequenceState> GetState();

    /// <summary>
    /// Save state for an event sequence.
    /// </summary>
    /// <param name="state">The <see cref="EventSequenceState"/> to save.</param>
    /// <returns>Awaitable task.</returns>
    Task SaveState(EventSequenceState state);

    /// <summary>
    /// Get count of events in an event sequence.
    /// </summary>
    /// <param name="lastEventSequenceNumber">Optional last sequence number to count.</param>
    /// <param name="eventTypes">Event types to count for.</param>
    /// <param name="tags">Optional collection of <see cref="Tag">tags</see> to filter for - an event matches when it carries any of them.</param>
    /// <returns>Total number of events.</returns>
    Task<EventCount> GetCount(EventSequenceNumber? lastEventSequenceNumber = null, IEnumerable<EventType>? eventTypes = null, IEnumerable<Tag>? tags = null);

    /// <summary>
    /// Append a single event to the event store.
    /// </summary>
    /// <param name="sequenceNumber">The unique <see cref="EventSequenceNumber">sequence number</see> within the event sequence.</param>
    /// <param name="eventSourceType">The <see cref="EventSourceType">event source</see> to append for.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> to append for.</param>
    /// <param name="eventStreamType">the <see cref="EventStreamType"/> to append to.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/> to append to.</param>
    /// <param name="eventType">The <see cref="EventType">type of event</see> to append.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedByChain">The chain of <see cref="IdentityId"/> representing the person, system or service that caused the event.</param>
    /// <param name="tags">Collection of tags associated with the event.</param>
    /// <param name="occurred">The date and time the event occurred.</param>
    /// <param name="content">The content of the event per generation.</param>
    /// <param name="contentHashes">The content hashes per generation.</param>
    /// <param name="subject">Optional <see cref="Subject"/> that identifies the compliance target for the event.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
        EventSequenceNumber sequenceNumber,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        IEnumerable<Tag> tags,
        DateTimeOffset occurred,
        IDictionary<EventTypeGeneration, ExpandoObject> content,
        IDictionary<EventTypeGeneration, EventHash> contentHashes,
        Subject? subject = null);

    /// <summary>
    /// Appends a single event with structured named tags. Providers without support reject nonempty tags before writing.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number.</param>
    /// <param name="eventSourceType">The event source type.</param>
    /// <param name="eventSourceId">The event source id.</param>
    /// <param name="eventStreamType">The event stream type.</param>
    /// <param name="eventStreamId">The event stream id.</param>
    /// <param name="eventType">The event type.</param>
    /// <param name="correlationId">The correlation id.</param>
    /// <param name="causation">The causation chain.</param>
    /// <param name="causedByChain">The identity chain.</param>
    /// <param name="tags">The legacy tags.</param>
    /// <param name="occurred">The occurrence time.</param>
    /// <param name="content">The content by generation.</param>
    /// <param name="contentHashes">The hashes by generation.</param>
    /// <param name="subject">The subject.</param>
    /// <param name="namedTags">The named tags.</param>
    /// <returns>The append result.</returns>
    /// <exception cref="NamedTagsNotSupported">Named tags cannot be persisted by this provider.</exception>
    Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
        EventSequenceNumber sequenceNumber,
        EventSourceType eventSourceType,
        EventSourceId eventSourceId,
        EventStreamType eventStreamType,
        EventStreamId eventStreamId,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        IEnumerable<Tag> tags,
        DateTimeOffset occurred,
        IDictionary<EventTypeGeneration, ExpandoObject> content,
        IDictionary<EventTypeGeneration, EventHash> contentHashes,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags)
    {
        if (namedTags.Count > 0)
        {
            throw new NamedTagsNotSupported();
        }

        return Append(sequenceNumber, eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, correlationId, causation, causedByChain, tags, occurred, content, contentHashes, subject);
    }

    /// <summary>
    /// Append multiple events to the event store transactional.
    /// </summary>
    /// <param name="events">Collection of events to append.</param>
    /// <returns>Result with appended events or duplicate sequence number error.</returns>
    Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendMany(IEnumerable<EventToAppendToStorage> events);

    /// <summary>
    /// Appends a batch with per-event named tags. An unsupported provider must reject named tags before writing any event.
    /// </summary>
    /// <param name="events">The events to append.</param>
    /// <returns>The append result.</returns>
    /// <exception cref="NamedTagsNotSupported">The provider cannot persist named tags.</exception>
    Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendManyWithNamedTags(IEnumerable<EventToAppendToStorage> events)
    {
        var batch = events.ToArray();
        if (batch.Any(@event => @event.NamedTags.Count > 0))
        {
            throw new NamedTagsNotSupported();
        }

        return AppendMany(batch);
    }

    /// <summary>
    /// Revise a single event in the event store.
    /// </summary>
    /// <param name="sequenceNumber">The unique <see cref="EventSequenceNumber">sequence number</see> within the event sequence.</param>
    /// <param name="eventType">The <see cref="EventType">type of event</see> to revise.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedByChain">The chain of <see cref="IdentityId"/> representing the person, system or service that caused the event.</param>
    /// <param name="occurred">The date and time the revision occurred.</param>
    /// <param name="content">The content of the event.</param>
    /// <param name="hash">The <see cref="EventHash"/> of the revised event content.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task Revise(EventSequenceNumber sequenceNumber, EventType eventType, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred, ExpandoObject content, EventHash hash);

    /// <summary>
    /// Redact an event at a specific sequence number.
    /// </summary>
    /// <param name="sequenceNumber"><see cref="EventSequenceNumber"/> to redact.</param>
    /// <param name="reason">Reason for redacting.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedByChain">The chain of <see cref="IdentityId"/> representing the person, system or service that caused the event.</param>
    /// <param name="occurred">The date and time the redaction occurred.</param>
    /// <returns>Affected event.</returns>
    Task<AppendedEvent> Redact(EventSequenceNumber sequenceNumber, RedactionReason reason, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred);

    /// <summary>
    /// Redact all events for a specific <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to redact.</param>
    /// <param name="reason">Reason for redacting.</param>
    /// <param name="eventTypes">Optionally any specific event types.</param>
    /// <param name="correlationId">The <see cref="CorrelationId"/> for the event.</param>
    /// <param name="causation">Collection of <see cref="Causation"/>.</param>
    /// <param name="causedByChain">The chain of <see cref="IdentityId"/> representing the person, system or service that caused the event.</param>
    /// <param name="occurred">The date and time the redaction occurred.</param>
    /// <returns>Affected event types.</returns>
    Task<IEnumerable<EventType>> Redact(EventSourceId eventSourceId, RedactionReason reason, IEnumerable<EventType>? eventTypes, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred);

    /// <summary>
    /// Get the sequence number of the first event as part of the filtered event types.
    /// </summary>
    /// <param name="eventTypes">Optional event types to get for.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to get for. It won't filter by this if omitted.</param>
    /// <returns>The last sequence number. If providing event types, this will give the last sequence number from the selection of event types.</returns>
    Task<EventSequenceNumber> GetHeadSequenceNumber(IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null);

    /// <summary>
    /// Get the sequence number of the last event as part of the filtered event types.
    /// </summary>
    /// <param name="eventTypes">Optional event types to get for.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to get for. It won't filter by this if omitted.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/>.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/>.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/>.</param>
    /// <returns>The last sequence number. If providing event types, this will give the last sequence number from the selection of event types.</returns>
    Task<EventSequenceNumber> GetTailSequenceNumber(
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = null,
        EventStreamId? eventStreamId = null,
        EventStreamType? eventStreamType = null);

    /// <summary>
    /// Get the tail sequence numbers for a specific event sequence and any of a given set of event types.
    /// </summary>
    /// <param name="eventTypes">Event types to get for.</param>
    /// <returns>The <see cref="TailEventSequenceNumbers"/>.</returns>
    Task<TailEventSequenceNumbers> GetTailSequenceNumbers(IEnumerable<EventType> eventTypes);

    /// <summary>
    /// Get the sequence number of the last event as part for given event types.
    /// </summary>
    /// <param name="eventTypes">Event types to get for.</param>
    /// <returns>A dictionary of <see cref="EventType"/> tp <see cref="EventSequenceNumber"/>.</returns>
    Task<IImmutableDictionary<EventType, EventSequenceNumber>> GetTailSequenceNumbersForEventTypes(IEnumerable<EventType> eventTypes);

    /// <summary>
    /// Get the next sequence number greater or equal to a specific sequence number with optionally filtered on event types and event source id.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number to search from.</param>
    /// <param name="eventTypes">Optional event types to get for.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to get for. It won't filter by this if omitted.</param>
    /// <returns>
    /// <p>The last sequence number.</p>
    /// <p>If providing event types, this will give the last sequence number from the selection of event types.</p>
    /// <p>If no event is found, it will return <see cref="EventSequenceNumber.Unavailable"/>.</p>
    /// </returns>
    Task<EventSequenceNumber> GetNextSequenceNumberGreaterOrEqualThan(EventSequenceNumber sequenceNumber, IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null);

    /// <summary>
    /// Check if there are any events for an event source.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to check for.</param>
    /// <returns>True if it has, false if not.</returns>
    Task<bool> HasEventsFor(EventSourceId eventSourceId);

    /// <summary>
    /// Try to get the last event of a specific event type for an event source before the current <see cref="EventSequenceNumber"/>.
    /// </summary>
    /// <param name="eventTypeId"><see cref="EventTypeId"/> to check for.</param>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to check for.</param>
    /// <param name="currentSequenceNumber">The current<see cref="EventSequenceNumber"/> to get the last event applied before this, if any.</param>
    /// <returns><see cref="Option{T}"/> of <see cref="AppendedEvent"/>.</returns>
    Task<Catch<Option<AppendedEvent>>> TryGetLastEventBefore(EventTypeId eventTypeId, EventSourceId eventSourceId, EventSequenceNumber currentSequenceNumber);

    /// <summary>
    /// Gets the event at a specific sequence number.
    /// </summary>
    /// <param name="sequenceNumber">The sequence number the event is at.</param>
    /// <returns>The <see cref="AppendedEvent"/> found.</returns>
    Task<AppendedEvent> GetEventAt(EventSequenceNumber sequenceNumber);

    /// <summary>
    /// Reads only metadata at the supplied sequence locators. Missing events are omitted.
    /// </summary>
    /// <param name="sequenceNumbers">The bounded collection of locators.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The stored metadata, without event content.</returns>
    /// <exception cref="EventMetadataReadsNotSupported">The provider does not support metadata-only reads.</exception>
    Task<IReadOnlyList<StoredEventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default)
        => throw new EventMetadataReadsNotSupported();

    /// <summary>
    /// Get the last instance of the specified event types for a specific event source.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to get for.</param>
    /// <param name="eventTypes">Any in the collection of <see cref="EventTypeId"/> to get for.</param>
    /// <returns>The <see cref="AppendedEvent"/> found.</returns>
    Task<Option<AppendedEvent>> TryGetLastInstanceOfAny(EventSourceId eventSourceId, IEnumerable<EventTypeId> eventTypes);

    /// <summary>
    /// Gets a bounded history window for each source, including its latest matching predecessor.
    /// </summary>
    /// <param name="eventSourceIds">The sources to read. Duplicate sources are ignored.</param>
    /// <param name="eventTypes">The eligible event type ids, across generations.</param>
    /// <param name="from">The inclusive lower boundary of the window.</param>
    /// <param name="upTo">The inclusive upper boundary, also applied to the predecessor.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>
    /// Events ordered by sequence number per source: the latest matching event before <paramref name="from"/>,
    /// followed by all matching events in [from, upTo]. Sources without matches are omitted. Empty source or type
    /// sets return no matches. When from exceeds upTo, only the latest event at or before upTo is returned.
    /// Older predecessors can be requested on demand by reducing upTo if a candidate cannot be resolved.
    /// </returns>
    Task<IReadOnlyDictionary<EventSourceId, IReadOnlyList<AppendedEvent>>> GetInstancesOfAnyInRange(
        IEnumerable<EventSourceId> eventSourceIds,
        IEnumerable<EventTypeId> eventTypes,
        EventSequenceNumber from,
        EventSequenceNumber upTo,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the latest instance of any supplied type for each source in the whole event sequence, without an upper sequence bound.
    /// </summary>
    /// <param name="eventSourceIds">The sources to look up. Duplicate sources are read once.</param>
    /// <param name="eventTypes">The event types to match. An empty collection matches no events.</param>
    /// <returns>One entry per distinct source, including <see cref="Option{T}"/> values for missing sources.</returns>
    Task<IReadOnlyDictionary<EventSourceId, Option<AppendedEvent>>> GetLastInstancesOfAny(IEnumerable<EventSourceId> eventSourceIds, IEnumerable<EventTypeId> eventTypes);

    /// <summary>
    /// Get events using a specific sequence number as starting point within the event sequence.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> to get from.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to filter for.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to filter for.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to filter for.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to filter for.</param>
    /// <param name="eventTypes">Optional collection of <see cref="EventType">event types</see> to filter for.</param>
    /// <param name="tags">Optional collection of <see cref="Tag">tags</see> to filter for - an event matches when it carries any of them.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns><see cref="IEventCursor"/>.</returns>
    Task<IEventCursor> GetFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get events from a sequence number, including original content and revisions.
    /// </summary>
    /// <remarks>
    /// The default body reads the current event only and does not load history. A storage that keeps original content or revisions must override it.
    /// </remarks>
    /// <param name="sequenceNumber">The inclusive starting sequence number.</param>
    /// <param name="eventSourceId">Optional event source identity.</param>
    /// <param name="eventSourceType">Optional event source type.</param>
    /// <param name="eventStreamType">Optional event stream type.</param>
    /// <param name="eventStreamId">Optional event stream identity.</param>
    /// <param name="eventTypes">Optional event types.</param>
    /// <param name="tags">Optional tags.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A history-bearing event cursor.</returns>
    Task<IEventCursor> GetFromSequenceNumberWithHistory(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        GetFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken);

    /// <summary>
    /// Reads a bounded keyset window, ordered by sequence number without offset paging or counting.
    /// </summary>
    /// <param name="from">Inclusive lower bound, regardless of read direction.</param>
    /// <param name="until">Inclusive upper bound, regardless of read direction.</param>
    /// <param name="limit">Positive maximum number of matching events to read, including any caller's lookahead.</param>
    /// <param name="descending">Whether to read newest first.</param>
    /// <param name="eventSourceId">Optional event source; unspecified or empty does not narrow.</param>
    /// <param name="eventSourceType">Optional source type; default, unspecified or empty does not narrow.</param>
    /// <param name="eventStreamType">Optional stream type; all or empty does not narrow.</param>
    /// <param name="eventStreamId">Optional stream; default or empty does not narrow.</param>
    /// <param name="eventTypes">Optional event types; null or empty does not narrow.</param>
    /// <param name="tags">Optional tags to match any of; null or empty does not narrow.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>A cursor over at most <paramref name="limit"/> matching events in read order. Reversed bounds return no events.</returns>
    /// <exception cref="InvalidEventSequenceWindowLimit">The limit is not positive.</exception>
    Task<IEventCursor> GetWindow(EventSequenceNumber from, EventSequenceNumber until, int limit, bool descending, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get events within a specific sequence number range.
    /// </summary>
    /// <param name="start">Start of the range.</param>
    /// <param name="end">End of the range.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to filter for.</param>
    /// <param name="eventTypes">Optional collection of <see cref="EventType">event types</see> to filter for.</param>
    /// <param name="tags">Optional collection of <see cref="Tag">tags</see> to filter for - an event matches when it carries any of them.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns><see cref="IEventCursor"/>.</returns>
    Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get events within a sequence number range, including original content and revisions.
    /// </summary>
    /// <remarks>
    /// The default body reads the current event only and does not load history. A storage that keeps original content or revisions must override it.
    /// </remarks>
    /// <param name="start">Inclusive start of the range.</param>
    /// <param name="end">Inclusive end of the range.</param>
    /// <param name="eventSourceId">Optional event source identity.</param>
    /// <param name="eventTypes">Optional event types.</param>
    /// <param name="tags">Optional tags.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A history-bearing event cursor.</returns>
    Task<IEventCursor> GetRangeWithHistory(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        GetRange(start, end, eventSourceId, eventTypes, tags, cancellationToken);

    /// <summary>
    /// Read attempted append slots from committed storage to settle an uncertain outcome.
    /// </summary>
    /// <param name="first">First attempted slot, inclusive.</param>
    /// <param name="last">Last attempted slot, inclusive.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns>A cursor over committed events in the range.</returns>
    Task<IEventCursor> ReadBackAppend(EventSequenceNumber first, EventSequenceNumber last, CancellationToken cancellationToken = default) =>
        GetRange(first, last, cancellationToken: cancellationToken);

    /// <summary>
    /// Get a bounded range, narrowed by observer event source and stream types where supported.
    /// </summary>
    /// <param name="start">Start of the range.</param>
    /// <param name="end">End of the range.</param>
    /// <param name="eventSourceId">Optional event source identity.</param>
    /// <param name="eventTypes">Optional event types.</param>
    /// <param name="tags">Optional tags.</param>
    /// <param name="eventSourceType">Optional event source type.</param>
    /// <param name="eventStreamType">Optional event stream type.</param>
    /// <param name="cancellationToken">Cancellation token.</param>
    /// <returns><see cref="IEventCursor"/>.</returns>
    Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId, IEnumerable<EventType>? eventTypes, IEnumerable<Tag>? tags, EventSourceType? eventSourceType, EventStreamType? eventStreamType, CancellationToken cancellationToken) =>
        GetRange(start, end, eventSourceId, eventTypes, tags, cancellationToken);

    /// <summary>
    /// Get events with a limit starting from a specific sequence number.
    /// </summary>
    /// <param name="start">The starting <see cref="EventSequenceNumber"/>.</param>
    /// <param name="limit">The maximum number of events to retrieve.</param>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to filter for.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to filter for.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to filter for.</param>
    /// <param name="eventTypes">Optional collection of <see cref="EventType">event types</see> to filter for.</param>
    /// <param name="tags">Optional collection of <see cref="Tag">tags</see> to filter for - an event matches when it carries any of them.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns><see cref="IEventCursor"/>.</returns>
    Task<IEventCursor> GetEventsWithLimit(
        EventSequenceNumber start,
        int limit,
        EventSourceId? eventSourceId = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = default,
        IEnumerable<Tag>? tags = default,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the number of events matching a set of criteria.
    /// </summary>
    /// <param name="criteria">The <see cref="EventSequenceQueryCriteria"/> narrowing the events counted.</param>
    /// <returns>Number of matching events.</returns>
    Task<EventCount> GetCountMatching(EventSequenceQueryCriteria criteria);

    /// <summary>
    /// Get a page of events matching a set of criteria.
    /// </summary>
    /// <param name="criteria">The <see cref="EventSequenceQueryCriteria"/> narrowing the events returned.</param>
    /// <param name="skip">Number of matching events to skip before the page starts.</param>
    /// <param name="take">Maximum number of events in the page.</param>
    /// <param name="sort">How to order the events, or <see langword="null"/> for <see cref="EventSequenceQuerySort.Default"/>.</param>
    /// <param name="cancellationToken">Optional <see cref="CancellationToken"/>.</param>
    /// <returns><see cref="IEventCursor"/> over the page.</returns>
    /// <remarks>
    /// The order is applied in storage rather than to the page, so paging through a sorted query
    /// walks the whole matching set in that order rather than sorting each page on its own.
    /// </remarks>
    Task<IEventCursor> GetPage(EventSequenceQueryCriteria criteria, int skip, int take, EventSequenceQuerySort? sort = null, CancellationToken cancellationToken = default);

    /// <summary>
    /// Get the number of matching events per time bucket, for driving a time range picker.
    /// </summary>
    /// <param name="resolution">The <see cref="HistogramResolution"/> defining the bucket size.</param>
    /// <param name="criteria">The <see cref="EventSequenceQueryCriteria"/> narrowing the events counted.</param>
    /// <param name="maximumDuration">Optional execution limit for providers that enforce a deadline in storage.</param>
    /// <param name="cancellationToken">Cancels the aggregation.</param>
    /// <returns>Buckets that contain at least one event, ordered by time ascending.</returns>
    Task<IEnumerable<HistogramBucket>> GetHistogram(
        HistogramResolution resolution,
        EventSequenceQueryCriteria criteria,
        TimeSpan? maximumDuration = null,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replace the generational content for an event at a specific sequence number.
    /// Retained for compatibility; generation backfill uses the guarded, add-only operation instead.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the event to update.</param>
    /// <param name="content">The new content per <see cref="EventTypeGeneration"/>.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task ReplaceGenerationContent(EventSequenceNumber sequenceNumber, IDictionary<EventTypeGeneration, ExpandoObject> content);

    /// <summary>
    /// Reads protected base content independently of revision delivery.
    /// </summary>
    /// <param name="sequenceNumber">The event to read.</param>
    /// <returns>The stored generations, or null when the event does not exist.</returns>
    Task<StoredEventGenerations?> GetStoredGenerations(EventSequenceNumber sequenceNumber);

    /// <summary>
    /// Atomically adds missing generations, hashes and provenance without replacing existing content.
    /// </summary>
    /// <param name="observed">The snapshot to guard against concurrent revision, redaction or source changes.</param>
    /// <param name="generations">The generations to add.</param>
    /// <returns>True if all generations were added; false on a conflict or an existing target.</returns>
    Task<bool> TryAddGenerations(StoredEventGenerations observed, IEnumerable<GenerationToAdd> generations);
}
