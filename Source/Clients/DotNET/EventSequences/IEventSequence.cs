// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences.Concurrency;
using Cratis.Chronicle.EventSources;
using Cratis.Chronicle.Imports;
using Cratis.Monads;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Defines the client event sequence.
/// </summary>
public interface IEventSequence
{
    /// <summary>
    /// Gets the <see cref="EventSequenceId"/> for the event sequence.
    /// </summary>
    EventSequenceId Id { get; }

    /// <summary>
    /// Gets an observable that emits a collection of <see cref="AppendedEventWithResult"/> after each append operation.
    /// </summary>
    /// <remarks>
    /// Both single-event and batch append operations
    /// emit through this observable. A single-event append emits a collection of one element;
    /// a batch append emits the full batch. Subscribers receive the notification after the operation has completed, whether it succeeded or failed.
    /// This observable does not fire for transactional appends through <see cref="ITransactionalEventSequence"/>.
    /// </remarks>
    IObservable<IEnumerable<AppendedEventWithResult>> AppendOperations { get; }

    /// <summary>
    /// Gets the transactional event sequence.
    /// </summary>
    /// <remarks>
    /// Use this when you want to typically append events to the event sequence as a transaction that takes place in the same unit of work.
    /// This is very useful when you have disperse event sources that you want to append events to in a single transaction, typically within one request.
    /// Using this will also mean that any result will be handled by Chronicle infrastructure and bubbled up, typically when using Chronicle with ASP.NET Core.
    /// </remarks>
    ITransactionalEventSequence Transactional { get; }

    /// <summary>
    /// Gets a value indicating whether this implementation can append with an <see cref="IdempotencyKey"/>. Defaults to <see langword="false"/>.
    /// </summary>
    /// <remarks>
    /// Check this before choosing keyed appends when an older kernel may be connected; a keyed append never falls back to an unkeyed one.
    /// </remarks>
    bool SupportsIdempotentAppends => false;

    /// <summary>
    /// Gets a value indicating whether this implementation can schedule appends, so the kernel appends an event when it is due. Defaults to <see langword="false"/>.
    /// </summary>
    bool SupportsScheduledAppends => false;

    /// <summary>
    /// Snapshots an event using this store's serializer and additional-information providers exactly once.
    /// </summary>
    /// <param name="event">The event to prepare.</param>
    /// <returns>Content reusable for append and verification on this sequence instance.</returns>
    /// <exception cref="PreparedEventsNotSupported">This implementation does not support preparation.</exception>
    Task<PreparedEvent> Prepare(object @event) => throw new PreparedEventsNotSupported();

    /// <summary>
    /// Appends prepared content without serializing the event or running providers again.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="preparedEvent">The content prepared by this sequence.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurrence time.</param>
    /// <param name="subject">Optional subject overriding the prepared event's subject.</param>
    /// <returns>The append outcome.</returns>
    /// <exception cref="PreparedEventsNotSupported">This implementation does not support prepared appends.</exception>
    /// <exception cref="PreparedEventBelongsToAnotherSequence">The content belongs to another sequence instance.</exception>
    Task<AppendResult> AppendPrepared(
        EventSourceId eventSourceId,
        PreparedEvent preparedEvent,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) => throw new PreparedEventsNotSupported();

    /// <summary>
    /// Appends prepared content through a registered event source definition without serializing the event or running providers again.
    /// </summary>
    /// <param name="eventSource">The type of the <see cref="IEventSource"/> to append through.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the event source instance.</param>
    /// <param name="preparedEvent">The content prepared by this sequence.</param>
    /// <param name="eventStream">Optional name of a stream declared by the event source.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> within the stream. The format is left to the caller.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the event.</param>
    /// <param name="tags">Optional tags to associate with the event.</param>
    /// <param name="concurrencyScope">Optional <see cref="ConcurrencyScope"/>. When not set it is narrowed to the dimensions the definition declares.</param>
    /// <param name="occurred">Optional time the event occurred.</param>
    /// <param name="subject">Optional subject overriding the prepared event's subject.</param>
    /// <returns>The append outcome.</returns>
    /// <exception cref="UnknownEventSource">The type is not a discovered event source.</exception>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">The stream is not declared by the event source.</exception>
    /// <exception cref="PreparedEventsNotSupported">This implementation does not support prepared appends.</exception>
    /// <exception cref="PreparedEventBelongsToAnotherSequence">The content belongs to another sequence instance.</exception>
    Task<AppendResult> AppendPreparedThroughEventSource(
        Type eventSource,
        EventSourceId eventSourceId,
        PreparedEvent preparedEvent,
        string? eventStream = default,
        EventStreamId? eventStreamId = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) => throw new PreparedEventsNotSupported();

    /// <summary>
    /// Compares prepared content with the complete, strictly released content at an exact sequence number.
    /// </summary>
    /// <param name="sequenceNumber">The event to verify.</param>
    /// <param name="preparedEvent">Content prepared by this sequence, in the generation to compare.</param>
    /// <param name="eventSourceId">Optional event source to require.</param>
    /// <returns>Equal, different, or unavailable. Unavailable is never proof of a duplicate.</returns>
    /// <exception cref="PreparedEventBelongsToAnotherSequence">The content belongs to another sequence instance.</exception>
    Task<ContentVerificationResult> VerifyContent(EventSequenceNumber sequenceNumber, PreparedEvent preparedEvent, EventSourceId? eventSourceId = default) =>
        Task.FromResult(ContentVerificationResult.Unavailable);

    /// <summary>
    /// Get all events for a specific <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to get for.</param>
    /// <param name="filterEventTypes">Collection of <see cref="EventType"/> to get for.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to narrow to. Omit, or pass <see cref="EventStreamType.All"/>, to not narrow.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to narrow to. Omit, or pass <see cref="EventStreamId.Default"/>, to not narrow.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to narrow to. Omit, or pass <see cref="EventSourceType.Default"/> or <see cref="EventSourceType.Unspecified"/>, to not narrow.</param>
    /// <returns>A collection of <see cref="AppendedEvent"/>.</returns>
    Task<IImmutableList<AppendedEvent>> GetForEventSourceIdAndEventTypes(EventSourceId eventSourceId, IEnumerable<EventType> filterEventTypes, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, EventSourceType? eventSourceType = default);

    /// <summary>
    /// Reads metadata without event content at one locator. Authorize the read before calling.
    /// </summary>
    /// <param name="sequenceNumber">The sequence locator.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The metadata, or null if the event does not exist.</returns>
    /// <exception cref="EventMetadataReadsNotSupported">The implementation does not support metadata reads.</exception>
    Task<EventMetadata?> GetMetadataAt(EventSequenceNumber sequenceNumber, CancellationToken cancellationToken = default)
        => throw new EventMetadataReadsNotSupported();

    /// <summary>
    /// Reads metadata at up to 500 locators without event content. Missing events are omitted.
    /// Authorize the read before calling. Identity names resolve at read time, not append time.
    /// </summary>
    /// <param name="sequenceNumbers">The sequence locators.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The matching metadata keyed by locator.</returns>
    /// <exception cref="TooManyEventLocators">More than 500 locators were supplied.</exception>
    /// <exception cref="EventMetadataReadsNotSupported">The implementation does not support metadata reads.</exception>
    Task<IImmutableDictionary<EventSequenceNumber, EventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default)
        => throw new EventMetadataReadsNotSupported();

    /// <summary>
    /// Check if there are events for a specific <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to check for.</param>
    /// <returns>True if it has, false if not.</returns>
    Task<bool> HasEventsFor(EventSourceId eventSourceId);

    /// <summary>
    /// Get all events after and including the given <see cref="EventSequenceNumber"/> with optional <see cref="EventSourceId"/> and <see cref="IEnumerable{T}"/> of <see cref="EventType"/> for filtering.
    /// </summary>
    /// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the first event to get from.</param>
    /// <param name="eventSourceId">The optional <see cref="EventSourceId"/>.</param>
    /// <param name="filterEventTypes">The optional <see cref="IEnumerable{T}"/> of <see cref="EventType"/>.</param>
    /// <returns>A collection of <see cref="AppendedEvent"/>.</returns>
    Task<IImmutableList<AppendedEvent>> GetFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, IEnumerable<EventType>? filterEventTypes = default);

    /// <summary>
    /// Reads one bounded keyset page in the requested direction.
    /// </summary>
    /// <param name="request">The inclusive bounds, count and filters.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The events in read order and the next inclusive start, if more matching events remain.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support paged reads.</exception>
    Task<EventSequencePage> GetPage(EventSequencePageRequest request, CancellationToken cancellationToken = default) =>
        throw new NotSupportedException("This event sequence does not support paged reads.");

    /// <summary>
    /// Reads a bounded newest-first page starting at the tail.
    /// </summary>
    /// <param name="count">The maximum events to return, between 1 and 1000.</param>
    /// <param name="filter">Optional filters applied in storage.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    /// <returns>The latest events and the next inclusive start toward older events.</returns>
    Task<EventSequencePage> GetLatest(int count, EventSequenceFilter? filter = default, CancellationToken cancellationToken = default) =>
        GetPage(EventSequencePageRequest.Backward(null, count, filter), cancellationToken);

    /// <summary>
    /// Gets events with confirmed erased paths in current released content, using dotted members and bracketed indices.
    /// Empty metadata is not proof of no erasure. Original, revision and generational content are not covered.
    /// </summary>
    /// <param name="sequenceNumber">The inclusive first sequence number.</param>
    /// <param name="eventSourceId">Optional event source filter.</param>
    /// <param name="filterEventTypes">Optional event type filters.</param>
    /// <returns>The events with erased-path metadata, not an erasure audit.</returns>
    /// <exception cref="ErasedPropertiesReadsNotSupported">The implementation does not support erased-path reads.</exception>
    Task<IImmutableList<AppendedEvent>> GetFromSequenceNumberWithErasedProperties(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, IEnumerable<EventType>? filterEventTypes = default)
        => throw new ErasedPropertiesReadsNotSupported();

    /// <summary>
    /// Get the next sequence number.
    /// </summary>
    /// <returns>Next sequence number.</returns>
    Task<EventSequenceNumber> GetNextSequenceNumber();

    /// <summary>
    /// Get the sequence number of the last (tail) event in the sequence.
    /// </summary>
    /// <param name="eventSourceId">Optional <see cref="EventSourceId"/> to get for. If not specified, it will return the tail sequence number for all event sources.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to get for. If not specified, it will return the tail sequence number for all event source types.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to get for. If not specified, it will return the tail sequence number for all event stream types.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to get for. If not specified, it will return the tail sequence number for all event streams.</param>
    /// <param name="filterEventTypes">Optional collection of <see cref="EventType"/> to filter by. If not specified, it will return the tail sequence number for all.</param>
    /// <returns>Tail sequence number.</returns>
    Task<EventSequenceNumber> GetTailSequenceNumber(
        EventSourceId? eventSourceId = default,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? filterEventTypes = default);

    /// <summary>
    /// Get the tail sequence number with cancellation support.
    /// </summary>
    /// <param name="cancellationToken">The token that stops waiting for the connection and is forwarded to the RPC. RPC cancellation requires transport acknowledgement.</param>
    /// <param name="eventSourceId">Optional event source identifier to filter by.</param>
    /// <param name="eventSourceType">Optional event source type to filter by.</param>
    /// <param name="eventStreamType">Optional event stream type to filter by.</param>
    /// <param name="eventStreamId">Optional event stream identifier to filter by.</param>
    /// <param name="filterEventTypes">Optional event types to filter by.</param>
    /// <returns>The tail <see cref="EventSequenceNumber"/>.</returns>
    /// <exception cref="NotSupportedException">The implementation does not support cancellable tail reads. Legacy implementations do not fall back to the non-cancellable method.</exception>
    /// <exception cref="OperationCanceledException">The token is cancelled before dispatch, while waiting for the connection, or acknowledged as cancelled by the RPC.</exception>
    Task<EventSequenceNumber> GetTailSequenceNumberWithCancellation(
        CancellationToken cancellationToken,
        EventSourceId? eventSourceId = default,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? filterEventTypes = default) =>
        throw new NotSupportedException("This event sequence does not support cancellable tail reads.");

    /// <summary>
    /// Get the sequence number of the last (tail) event in the sequence for a specific observer.
    /// </summary>
    /// <param name="type">Type of observer to get for.</param>
    /// <returns>Tail sequence number.</returns>
    /// <remarks>
    /// This is based on the tail of the event types the observer is interested in.
    /// </remarks>
    Task<EventSequenceNumber> GetTailSequenceNumberForObserver(Type type);

    /// <summary>
    /// Append a single event to the event store.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> to append for.</param>
    /// <param name="event">The event.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to append to. Defaults to <see cref="EventStreamType.All"/>.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to append to. Defaults to <see cref="EventStreamId.Default"/>.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to append to. Defaults to <see cref="EventSourceType.Default"/>.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the event. Defaults to <see cref="ICorrelationIdAccessor.Current"/>.</param>
    /// <param name="tags">Optional collection of tags to associate with the event. Will be combined with any static tags from the event type.</param>
    /// <param name="concurrencyScope">Optional <see cref="ConcurrencyScope"/> to use for concurrency control. Defaults to <see cref="ConcurrencyScope.None"/>.</param>
    /// <param name="occurred">Optional <see cref="DateTimeOffset"/> specifying when the event occurred. If not set, the server will set it to approximately the time of append.</param>
    /// <param name="subject">Optional <see cref="Subject"/> identifying the target the event is about. Used as the identity for compliance concerns such as PII encryption keys. When omitted, the <paramref name="eventSourceId"/> is used as the subject.</param>
    /// <returns><see cref="AppendResult"/> with details about whether or not it succeeded and more.</returns>
    Task<AppendResult> Append(
        EventSourceId eventSourceId,
        object @event,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default);

    /// <summary>
    /// Append a collection of events to the event store as a transaction.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> to append for.</param>
    /// <param name="events">Collection of events to append.</param>
    /// <param name="eventStreamType">Optional <see cref="EventStreamType"/> to append to. Defaults to <see cref="EventStreamType.All"/>.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> to append to. Defaults to <see cref="EventStreamId.Default"/>.</param>
    /// <param name="eventSourceType">Optional <see cref="EventSourceType"/> to append to. Defaults to <see cref="EventSourceType.Default"/>.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the event. Defaults to <see cref="ICorrelationIdAccessor.Current"/>.</param>
    /// <param name="tags">Optional collection of tags to associate with all events. Will be combined with any static tags from the event types.</param>
    /// <param name="concurrencyScope">Optional <see cref="ConcurrencyScope"/> to use for concurrency control. Defaults to <see cref="ConcurrencyScope.None"/>.</param>
    /// <param name="occurred">Optional <see cref="DateTimeOffset"/> specifying when the events occurred. If not set, the server will set it to approximately the time of append.</param>
    /// <param name="subject">Optional <see cref="Subject"/> identifying the target the events are about. Used as the identity for compliance concerns such as PII encryption keys.</param>
    /// <returns><see cref="AppendManyResult"/> with details about whether or not it succeeded and more.</returns>
    /// <remarks>
    /// All events will be committed as one operation for the underlying data store.
    /// </remarks>
    Task<AppendManyResult> AppendMany(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default);

    /// <summary>
    /// Append a collection of events to the event store as a transaction.
    /// </summary>
    /// <param name="events">Collection of <see cref="EventForEventSourceId"/> to append.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the event. Defaults to <see cref="ICorrelationIdAccessor.Current"/>.</param>
    /// <param name="tags">Optional collection of tags to associate with all events. Will be combined with any static tags from the event types.</param>
    /// <param name="concurrencyScopes">Optional <see cref="IDictionary{TKey, TValue}"/> of <see cref="EventSourceId"/> and <see cref="ConcurrencyScope"/> to use for concurrency control. Defaults to an empty dictionary.</param>
    /// <returns><see cref="AppendManyResult"/> with details about whether or not it succeeded and more.</returns>
    /// <remarks>
    /// All events will be committed as one operation for the underlying data store.
    /// When any event carries an <see cref="EventForEventSourceId.IdempotencyKey"/> the batch is appended once. Third-party
    /// implementations that override this method themselves drop those keys; check <see cref="SupportsIdempotentAppends"/> first.
    /// </remarks>
    Task<AppendManyResult> AppendMany(
        IEnumerable<EventForEventSourceId> events,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IDictionary<EventSourceId, ConcurrencyScope>? concurrencyScopes = default);

    /// <summary>
    /// Appends a batch atomically, requiring every supplied concurrency predicate to hold.
    /// </summary>
    /// <param name="events">The events in append order.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional shared tags.</param>
    /// <param name="concurrencyScopes">Ordered guards; labels may repeat for different predicates.</param>
    /// <returns>The atomic batch result.</returns>
    Task<AppendManyResult> AppendMany(
        IEnumerable<EventForEventSourceId> events,
        CorrelationId? correlationId,
        IEnumerable<string>? tags,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes)
    {
        var batch = new EventsWithConcurrencyScopes(events, concurrencyScopes);
        return AppendMany(batch.Events, correlationId, tags, batch.ConcurrencyScopes.ToDictionary(_ => _.Key, _ => _.Value));
    }

    /// <summary>
    /// Appends an event through a registered event source definition.
    /// </summary>
    /// <param name="eventSource">The type of the <see cref="IEventSource"/> to append through.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the event source instance.</param>
    /// <param name="event">The event to append.</param>
    /// <param name="eventStream">Optional name of a stream declared by the event source.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> within the stream. The format is left to the caller.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the event.</param>
    /// <param name="tags">Optional tags to associate with the event.</param>
    /// <param name="concurrencyScope">Optional <see cref="ConcurrencyScope"/>. When not set it is narrowed to the dimensions the definition declares.</param>
    /// <param name="occurred">Optional time the event occurred.</param>
    /// <param name="subject">Optional <see cref="Subject"/> of the event.</param>
    /// <returns><see cref="AppendResult"/> with details about whether or not it succeeded and more.</returns>
    /// <exception cref="UnknownEventSource">The type is not a discovered event source.</exception>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">The stream is not declared by the event source.</exception>
    /// <exception cref="EventSourcesNotSupported">The implementation does not support event sources.</exception>
    Task<AppendResult> AppendThroughEventSource(
        Type eventSource,
        EventSourceId eventSourceId,
        object @event,
        string? eventStream = default,
        EventStreamId? eventStreamId = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        throw new EventSourcesNotSupported(GetType());

    /// <summary>
    /// Appends several events through a registered event source definition.
    /// </summary>
    /// <param name="eventSource">The type of the <see cref="IEventSource"/> to append through.</param>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the event source instance.</param>
    /// <param name="events">The events to append.</param>
    /// <param name="eventStream">Optional name of a stream declared by the event source.</param>
    /// <param name="eventStreamId">Optional <see cref="EventStreamId"/> within the stream. The format is left to the caller.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the events.</param>
    /// <param name="tags">Optional tags to associate with the events.</param>
    /// <param name="concurrencyScope">Optional <see cref="ConcurrencyScope"/>. When not set it is narrowed to the dimensions the definition declares.</param>
    /// <param name="occurred">Optional time the events occurred.</param>
    /// <param name="subject">Optional <see cref="Subject"/> of the events.</param>
    /// <returns><see cref="AppendManyResult"/> with details about whether or not it succeeded and more.</returns>
    /// <exception cref="UnknownEventSource">The type is not a discovered event source.</exception>
    /// <exception cref="EventStreamDoesNotBelongToEventSource">The stream is not declared by the event source.</exception>
    /// <exception cref="EventSourcesNotSupported">The implementation does not support event sources.</exception>
    Task<AppendManyResult> AppendManyThroughEventSource(
        Type eventSource,
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        string? eventStream = default,
        EventStreamId? eventStreamId = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        throw new EventSourcesNotSupported(GetType());

    /// <summary>
    /// Append a single event with structured named tags.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="event">The event.</param>
    /// <param name="namedTags">Structured named tags for the event.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The append result.</returns>
    /// <exception cref="NamedTagsNotSupported">The implementation cannot append nonempty named tags.</exception>
    Task<AppendResult> AppendWithNamedTags(
        EventSourceId eventSourceId,
        object @event,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        namedTags.Any()
            ? throw new NamedTagsNotSupported(GetType())
            : Append(eventSourceId, @event, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <summary>
    /// Append events for one source with structured named tags.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="events">The events.</param>
    /// <param name="namedTags">Structured named tags for every event.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The batch result.</returns>
    /// <exception cref="NamedTagsNotSupported">The implementation cannot append nonempty named tags.</exception>
    Task<AppendManyResult> AppendManyWithNamedTags(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        namedTags.Any()
            ? throw new NamedTagsNotSupported(GetType())
            : AppendMany(eventSourceId, events, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <summary>
    /// Append events for several sources with structured named tags.
    /// </summary>
    /// <param name="events">The events, including their own named tags.</param>
    /// <param name="namedTags">Structured named tags shared by all events.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScopes">Optional concurrency scopes.</param>
    /// <returns>The batch result.</returns>
    /// <exception cref="NamedTagsNotSupported">The implementation cannot append nonempty named tags.</exception>
    Task<AppendManyResult> AppendManyWithNamedTags(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<NamedTag> namedTags,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IDictionary<EventSourceId, ConcurrencyScope>? concurrencyScopes = default)
    {
        var materializedEvents = events.ToArray();
        if (namedTags.Any() || materializedEvents.Any(_ => _.NamedTags.Any()))
        {
            throw new NamedTagsNotSupported(GetType());
        }

        return AppendMany(materializedEvents, correlationId, tags, concurrencyScopes);
    }

    /// <summary>
    /// Appends a batch with named tags and an ordered conjunction of guards.
    /// </summary>
    /// <param name="events">The events in append order.</param>
    /// <param name="namedTags">Shared named tags.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional shared tags.</param>
    /// <param name="concurrencyScopes">Ordered guards; labels may repeat for different predicates.</param>
    /// <returns>The atomic batch result.</returns>
    Task<AppendManyResult> AppendManyWithNamedTags(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<NamedTag> namedTags,
        CorrelationId? correlationId,
        IEnumerable<string>? tags,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>> concurrencyScopes)
    {
        var batch = new EventsWithConcurrencyScopes(events, concurrencyScopes);
        return AppendManyWithNamedTags(batch.Events, namedTags, correlationId, tags, batch.ConcurrencyScopes.ToDictionary(_ => _.Key, _ => _.Value));
    }

    /// <summary>
    /// Append a single event once: appending again with the same <paramref name="idempotencyKey"/> writes nothing and reports <see cref="AppendOutcome.AlreadyAppended"/>.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="event">The event.</param>
    /// <param name="idempotencyKey">The key identifying this append.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The append result, carrying the <see cref="AppendResult.Outcome"/>.</returns>
    /// <exception cref="IdempotentAppendsNotSupported">The kernel or this implementation cannot honor the key; nothing was sent.</exception>
    Task<AppendResult> AppendOnce(
        EventSourceId eventSourceId,
        object @event,
        IdempotencyKey idempotencyKey,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        throw new IdempotentAppendsNotSupported(GetType());

    /// <summary>
    /// Append events for one source once. The key is expanded per event with <see cref="IdempotencyKey.ForIndex(int)"/>.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="events">The events.</param>
    /// <param name="idempotencyKey">The key identifying this batch.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The batch result, carrying an <see cref="AppendManyResult.Outcomes"/> entry per event.</returns>
    /// <exception cref="IdempotentAppendsNotSupported">The kernel or this implementation cannot honor the key; nothing was sent.</exception>
    Task<AppendManyResult> AppendManyOnce(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IdempotencyKey idempotencyKey,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        throw new IdempotentAppendsNotSupported(GetType());

    /// <summary>
    /// Append a single event once, with structured named tags.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="event">The event.</param>
    /// <param name="idempotencyKey">The key identifying this append.</param>
    /// <param name="namedTags">Structured named tags for the event.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The append result, carrying the <see cref="AppendResult.Outcome"/>.</returns>
    /// <exception cref="NamedTagsNotSupported">The implementation cannot append nonempty named tags.</exception>
    /// <exception cref="IdempotentAppendsNotSupported">The kernel or this implementation cannot honor the key; nothing was sent.</exception>
    Task<AppendResult> AppendOnceWithNamedTags(
        EventSourceId eventSourceId,
        object @event,
        IdempotencyKey idempotencyKey,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        namedTags.Any()
            ? throw new NamedTagsNotSupported(GetType())
            : AppendOnce(eventSourceId, @event, idempotencyKey, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <summary>
    /// Append events for one source once, with structured named tags for every event.
    /// </summary>
    /// <param name="eventSourceId">The event source.</param>
    /// <param name="events">The events.</param>
    /// <param name="idempotencyKey">The key identifying this batch.</param>
    /// <param name="namedTags">Structured named tags for every event.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="concurrencyScope">Optional concurrency scope.</param>
    /// <param name="occurred">Optional occurred time.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The batch result, carrying an <see cref="AppendManyResult.Outcomes"/> entry per event.</returns>
    /// <exception cref="NamedTagsNotSupported">The implementation cannot append nonempty named tags.</exception>
    /// <exception cref="IdempotentAppendsNotSupported">The kernel or this implementation cannot honor the key; nothing was sent.</exception>
    Task<AppendManyResult> AppendManyOnceWithNamedTags(
        EventSourceId eventSourceId,
        IEnumerable<object> events,
        IdempotencyKey idempotencyKey,
        IEnumerable<NamedTag> namedTags,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        ConcurrencyScope? concurrencyScope = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        namedTags.Any()
            ? throw new NamedTagsNotSupported(GetType())
            : AppendManyOnce(eventSourceId, events, idempotencyKey, eventStreamType, eventStreamId, eventSourceType, correlationId, tags, concurrencyScope, occurred, subject);

    /// <summary>
    /// Revise a specific event in the event sequence with new content.
    /// </summary>
    /// <param name="sequenceNumber"><see cref="EventSequenceNumber"/> of the event to revise.</param>
    /// <param name="event">The event holding the revised content.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    /// <remarks>
    /// The type of <paramref name="event"/> has to be the same as the original event at the sequence number.
    /// Its generational information is taken into account when revising.
    /// </remarks>
    Task Revise(EventSequenceNumber sequenceNumber, object @event);

    /// <summary>
    /// Appends a compensating event for an event that is already in the event sequence.
    /// </summary>
    /// <param name="compensationFor"><see cref="EventSequenceNumber"/> of the event to compensate for.</param>
    /// <param name="event">The compensating event. Its type must be declared with <see cref="Events.CompensationForAttribute{TEventType}"/> for the type of the event being compensated.</param>
    /// <param name="correlationId">Optional <see cref="CorrelationId"/> of the event. Defaults to <see cref="ICorrelationIdAccessor.Current"/>.</param>
    /// <param name="tags">Optional collection of tags to associate with the event. Will be combined with any static tags from the event type.</param>
    /// <param name="occurred">Optional <see cref="DateTimeOffset"/> specifying when the event occurred. If not set, the server will set it to approximately the time of append.</param>
    /// <returns><see cref="AppendResult"/> with details about whether or not it succeeded and more.</returns>
    /// <remarks>
    /// Works like an append, except the event source, event stream and subject are taken from the event being compensated for.
    /// The original event is never changed; the new event records the original's sequence number as <see cref="Events.EventContext.CompensationFor"/>.
    /// </remarks>
    /// <exception cref="CompensationsNotSupported">This implementation does not support compensations.</exception>
    Task<AppendResult> Compensate(
        EventSequenceNumber compensationFor,
        object @event,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default) => throw new CompensationsNotSupported(GetType());

    /// <summary>
    /// Schedules an event to be appended when it is due: the kernel stores the intent durably and appends the event then.
    /// </summary>
    /// <param name="key">The key of the schedule, unique in the event sequence. Scheduling a key that is pending replaces it; scheduling the same content again changes nothing.</param>
    /// <param name="due">When the event is appended. A time in the past is appended as soon as the kernel delivers it.</param>
    /// <param name="eventSourceId">The event source the event is appended to.</param>
    /// <param name="event">The event.</param>
    /// <param name="eventStreamType">Optional stream type.</param>
    /// <param name="eventStreamId">Optional stream id.</param>
    /// <param name="eventSourceType">Optional source type.</param>
    /// <param name="correlationId">Optional correlation id. Defaults to <see cref="ICorrelationIdAccessor.Current"/>.</param>
    /// <param name="tags">Optional plain tags.</param>
    /// <param name="occurred">Optional occurred time. If not set, the event occurred when it was due.</param>
    /// <param name="subject">Optional subject.</param>
    /// <returns>The <see cref="ScheduleAppendResult"/>.</returns>
    /// <remarks>
    /// <para>
    /// Nothing enters the event sequence until the event is due: a schedule is stored intent, not a future event, so observers see
    /// it when it is appended. The event is appended as the identity that scheduled it, once, however delivery repeats.
    /// </para>
    /// <para>
    /// The event is held until it is due, so an event type with personal or protected data is rejected.
    /// </para>
    /// </remarks>
    /// <exception cref="ScheduledAppendsNotSupported">The kernel or this implementation cannot schedule appends; nothing was sent.</exception>
    Task<ScheduleAppendResult> ScheduleAppend(
        string key,
        DateTimeOffset due,
        EventSourceId eventSourceId,
        object @event,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        EventSourceType? eventSourceType = default,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        DateTimeOffset? occurred = default,
        Subject? subject = default) =>
        throw new ScheduledAppendsNotSupported(GetType());

    /// <summary>
    /// Appends events and schedules appends in one commit: the events and the schedules exist together or not at all.
    /// </summary>
    /// <param name="events">The events to append, for one or several event sources.</param>
    /// <param name="schedules">The events to append when they are due. A pending schedule of the same key is replaced.</param>
    /// <param name="correlationId">Optional correlation id. Defaults to <see cref="ICorrelationIdAccessor.Current"/>.</param>
    /// <param name="tags">Optional plain tags, applied to every event.</param>
    /// <param name="concurrencyScopes">Optional concurrency scopes per event source.</param>
    /// <returns>The <see cref="AppendManyResult"/>, whose <see cref="AppendManyResult.Schedules"/> says what happened to each schedule.</returns>
    /// <remarks>
    /// A refused event (a constraint, a concurrency violation), a refused schedule (an event type with personal or protected data, an invalid
    /// key) or a schedule whose key is being delivered at this moment refuses the whole call, and nothing is appended or scheduled.
    /// Use this where a command records a fact and the moment it ends: <c language="csharp">TrialGranted</c> with a scheduled <c language="csharp">TrialExpired</c>.
    /// </remarks>
    /// <exception cref="ScheduledAppendsNotSupported">The kernel or this implementation cannot commit scheduled appends with an append; nothing was sent.</exception>
    Task<AppendManyResult> AppendManyWithSchedules(
        IEnumerable<EventForEventSourceId> events,
        IEnumerable<ScheduledEvent> schedules,
        CorrelationId? correlationId = default,
        IEnumerable<string>? tags = default,
        IEnumerable<KeyValuePair<EventSourceId, ConcurrencyScope>>? concurrencyScopes = default) =>
        throw new ScheduledAppendsNotSupported(GetType());

    /// <summary>
    /// Cancels a scheduled append that is still pending, so its event is never appended.
    /// </summary>
    /// <param name="key">The key of the schedule.</param>
    /// <returns>The <see cref="CancelScheduledAppendResult"/>.</returns>
    /// <remarks>
    /// A cancel and the delivery cannot both win: whichever the kernel commits first decides. When the schedule is already being
    /// delivered, or was delivered, it is not cancelled and the result says so.
    /// </remarks>
    /// <exception cref="ScheduledAppendsNotSupported">The kernel or this implementation cannot schedule appends; nothing was sent.</exception>
    Task<CancelScheduledAppendResult> CancelScheduledAppend(string key) =>
        throw new ScheduledAppendsNotSupported(GetType());

    /// <summary>
    /// Gets a scheduled append.
    /// </summary>
    /// <param name="key">The key of the schedule.</param>
    /// <returns>The <see cref="ScheduledAppend"/>, or null when there is none.</returns>
    /// <exception cref="ScheduledAppendsNotSupported">The kernel or this implementation cannot schedule appends; nothing was sent.</exception>
    Task<ScheduledAppend?> GetScheduledAppend(string key) =>
        throw new ScheduledAppendsNotSupported(GetType());

    /// <summary>
    /// Gets the scheduled appends of the event sequence, earliest due first.
    /// </summary>
    /// <param name="eventSourceId">Only the schedules of this event source, or all when not given.</param>
    /// <param name="state">Only the schedules in this state, or all when not given.</param>
    /// <param name="limit">The most schedules to return. Defaults to 100 and is at most 1000.</param>
    /// <returns>The scheduled appends.</returns>
    /// <exception cref="ScheduledAppendsNotSupported">The kernel or this implementation cannot schedule appends; nothing was sent.</exception>
    Task<IEnumerable<ScheduledAppend>> GetScheduledAppends(
        EventSourceId? eventSourceId = default,
        ScheduledAppendState? state = default,
        int? limit = default) =>
        throw new ScheduledAppendsNotSupported(GetType());

    /// <summary>
    /// Redact an event at a specific sequence number.
    /// </summary>
    /// <param name="sequenceNumber"><see cref="EventSequenceNumber"/> to redact.</param>
    /// <param name="reason">Reason for redacting.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task Redact(EventSequenceNumber sequenceNumber, RedactionReason reason);

    /// <summary>
    /// Redact all events for a specific <see cref="EventSourceId"/>.
    /// </summary>
    /// <param name="eventSourceId"><see cref="EventSourceId"/> to redact.</param>
    /// <param name="reason">Reason for redacting.</param>
    /// <param name="clrEventTypes">Optionally any specific event types.</param>
    /// <returns>Awaitable <see cref="Task"/>.</returns>
    Task Redact(EventSourceId eventSourceId, RedactionReason reason, params Type[] clrEventTypes);

    /// <summary>
    /// Copy events from one <see cref="EventSourceId"/> to another within this event sequence, as a durable background job.
    /// </summary>
    /// <param name="sourceId">The <see cref="EventSourceId"/> to copy events from.</param>
    /// <param name="targetId">The <see cref="EventSourceId"/> to append the copies to.</param>
    /// <param name="clrEventTypes">Optionally the specific event types to copy. When none are given, events of every type are copied.</param>
    /// <returns>The identifier of the job performing the copy, which can be followed through the jobs service.</returns>
    /// <remarks>
    /// The copies are new events appended after the existing ones, so they get new sequence numbers and are observed like any other append.
    /// The source events are left untouched. The job is durable and resumes after a restart without appending any copy twice.
    /// </remarks>
    /// <exception cref="EventCopyNotSupported">The implementation does not support copying events.</exception>
    Task<Guid> Copy(EventSourceId sourceId, EventSourceId targetId, params Type[] clrEventTypes)
        => throw new EventCopyNotSupported();

    /// <summary>
    /// Complete a stream so that no further events can be appended to it.
    /// </summary>
    /// <param name="eventStreamType">The <see cref="EventStreamType"/> identifying the stream's type.</param>
    /// <param name="eventStreamId">The <see cref="EventStreamId"/> identifying the stream within the type.</param>
    /// <returns>A <see cref="Result{TSuccess, TError}"/> containing the tail <see cref="EventSequenceNumber"/> at the moment of completion on success, or a <see cref="CompleteStreamError"/> describing why the operation was rejected.</returns>
    /// <remarks>
    /// The default stream — <see cref="EventStreamType.All"/> paired with the default <see cref="EventStreamId"/> — can never be completed and will return
    /// <see cref="CompleteStreamError.DefaultStreamCannotBeCompleted"/>. Completing an already-completed stream returns
    /// <see cref="CompleteStreamError.AlreadyCompleted"/> and leaves the stream in its completed state. After a successful completion any subsequent
    /// append targeting the same stream results in a constraint violation of type <c language="csharp">StreamClosed</c>.
    /// </remarks>
    Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(EventStreamType eventStreamType, EventStreamId eventStreamId);

    /// <summary>
    /// Manually complete a nonempty scope, optionally guarded by its expected tail.
    /// </summary>
    /// <param name="scope">The scope to close.</param>
    /// <param name="expectedTailSequenceNumber">The expected scope tail, or null for no guard.</param>
    /// <returns>The sequence tail at closure, or a completion error.</returns>
    /// <exception cref="ClosedStreamScopesNotSupported">The implementation does not support scopes.</exception>
    /// <remarks>
    /// Covering manual closures return AlreadyCompleted. Event-owned coverage alone still writes a manual
    /// closure, so later reopening events cannot undo the operator's explicit decision.
    /// </remarks>
    Task<Result<EventSequenceNumber, CompleteStreamError>> CompleteStream(ClosedStreamScope scope, EventSequenceNumber? expectedTailSequenceNumber = default) =>
        throw new ClosedStreamScopesNotSupported();

    /// <summary>
    /// Check whether a scope is covered by a persisted closure.
    /// </summary>
    /// <param name="scope">The scope to inspect.</param>
    /// <returns>True if covered.</returns>
    /// <exception cref="ClosedStreamScopesNotSupported">The implementation does not support scopes.</exception>
    Task<bool> IsStreamCompleted(ClosedStreamScope scope) => throw new ClosedStreamScopesNotSupported();

    /// <summary>
    /// Check whether a stream is covered by a persisted closure.
    /// </summary>
    /// <param name="eventStreamType">The stream type.</param>
    /// <param name="eventStreamId">The stream identifier.</param>
    /// <returns>True if covered.</returns>
    Task<bool> IsStreamCompleted(EventStreamType eventStreamType, EventStreamId eventStreamId) =>
        IsStreamCompleted(ClosedStreamScope.ForStream(
            eventStreamType.Value.Length == 0 ? EventStreamType.All : eventStreamType,
            eventStreamId.Value.Length == 0 ? EventStreamId.Default : eventStreamId));

    /// <summary>
    /// Inspect closed scopes within optional dimensions.
    /// </summary>
    /// <param name="within">The scope filter, or null for all closures.</param>
    /// <returns>The matching closed scopes.</returns>
    /// <exception cref="ClosedStreamScopesNotSupported">The implementation does not support scopes.</exception>
    Task<IImmutableList<ClosedStream>> GetClosedStreams(ClosedStreamScope? within = default) => throw new ClosedStreamScopesNotSupported();

    /// <summary>
    /// Imports events into the event sequence, reading them lazily as they are uploaded (decision 0023).
    /// </summary>
    /// <param name="events">The events, in the order they are to be committed. Each keeps its own occurred time, correlation, causation, caused-by identity, tags and generation.</param>
    /// <param name="options">Optional <see cref="ImportOptions"/>; by default an invalid event fails the whole import and nothing is committed.</param>
    /// <param name="progress">Optional <see cref="IProgress{T}"/> receiving the progress the kernel reports.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="ImportResult"/>.</returns>
    /// <exception cref="ImportsNotSupported">This event sequence does not support importing.</exception>
    Task<ImportResult> Import(
        IAsyncEnumerable<EventForEventSourceId> events,
        ImportOptions? options = default,
        IProgress<ImportProgress>? progress = default,
        CancellationToken cancellationToken = default) => throw new ImportsNotSupported();

    /// <summary>
    /// Imports events into the event sequence, reading them lazily as they are uploaded (decision 0023).
    /// </summary>
    /// <param name="events">The events, in the order they are to be committed.</param>
    /// <param name="options">Optional <see cref="ImportOptions"/>.</param>
    /// <param name="progress">Optional <see cref="IProgress{T}"/> receiving the progress the kernel reports.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="ImportResult"/>.</returns>
    /// <exception cref="ImportsNotSupported">This event sequence does not support importing.</exception>
    Task<ImportResult> Import(
        IEnumerable<EventForEventSourceId> events,
        ImportOptions? options = default,
        IProgress<ImportProgress>? progress = default,
        CancellationToken cancellationToken = default) => throw new ImportsNotSupported();

    /// <summary>
    /// Begins an import session, for producers that are not a single stream.
    /// </summary>
    /// <param name="options">Optional <see cref="ImportOptions"/>.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="IEventImport"/>.</returns>
    /// <exception cref="ImportsNotSupported">This event sequence does not support importing.</exception>
    Task<IEventImport> BeginImport(ImportOptions? options = default, CancellationToken cancellationToken = default) => throw new ImportsNotSupported();

    /// <summary>
    /// Reattaches to an import session that was begun earlier, for example by a process that stopped while staging.
    /// </summary>
    /// <param name="importId">The <see cref="ImportId"/> of the import.</param>
    /// <param name="options">Optional <see cref="ImportOptions"/>; the import keeps what it was begun with for invalid events.</param>
    /// <param name="cancellationToken">The <see cref="CancellationToken"/>.</param>
    /// <returns>The <see cref="IEventImport"/>, continuing after the events the kernel already holds.</returns>
    /// <exception cref="ImportCouldNotBegin">The import does not exist, or imports into another event sequence.</exception>
    /// <exception cref="Contracts.Queries.QueryFailed">The kernel refused to read the import.</exception>
    /// <exception cref="ImportsNotSupported">This event sequence does not support importing.</exception>
    Task<IEventImport> BeginImport(ImportId importId, ImportOptions? options = default, CancellationToken cancellationToken = default) => throw new ImportsNotSupported();
}
