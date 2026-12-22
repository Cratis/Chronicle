// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Dynamic;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.EventSequences.Branches;

/// <summary>
/// Represents production's event log as a rehearsal reads it up to its first own event: every event is a copy of
/// production's (see <see cref="BranchProvenance.Mirror"/>), at the sequence number it has in production.
/// </summary>
/// <param name="production">The <see cref="IEventSequenceStorage"/> of production's event log.</param>
/// <remarks>
/// <para>
/// A rehearsal's event log is numbered on from production's tail at its first own event, so it reads as one sequence:
/// production's events up to that point, then its own events and the copies of production's later events (see
/// <see cref="BranchEventSequences"/>). Production's events read through this view are marked as copies exactly like
/// the copies made later, so everything that treats copies differently - projections and reducers applying them only to
/// instances the rehearsal owns, reactors never seeing them, merges never merging them - treats them the same way.
/// </para>
/// <para>
/// The view is read-only: appends, revisions, redactions and the state of the sequence are refused, since they would
/// change production. Adding generations to an event is not a change of it, and goes to production as it would there.
/// </para>
/// </remarks>
public class MirroredEventSequenceStorage(IEventSequenceStorage production) : IEventSequenceStorage
{
    /// <inheritdoc/>
    public bool SupportsRevisionTracking => production.SupportsRevisionTracking;

    /// <summary>
    /// Gets the production storage whose events this view mirrors.
    /// </summary>
    internal IEventSequenceStorage Production => production;

    /// <summary>
    /// Mark an event of production as a copy, at the sequence number it has in production.
    /// </summary>
    /// <param name="event">The event of production.</param>
    /// <returns>The event as a copy.</returns>
    public static AppendedEvent AsCopy(AppendedEvent @event) =>
        BranchProvenance.IsMirrored(@event.Context.Causation)
            ? @event
            : @event with
            {
                Context = @event.Context with
                {
                    Causation = [.. @event.Context.Causation, BranchProvenance.ForMirror(@event.Context.SequenceNumber, @event.Context.Occurred)]
                }
            };

    /// <inheritdoc/>
    public string? SerializeContentForVerification(ExpandoObject content, JsonSchema schema) => production.SerializeContentForVerification(content, schema);

    /// <inheritdoc/>
    public Task EnsureIndexes() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<EventSequenceState> GetState() => throw new ProductionEventLogIsReadOnly("reading the state of the sequence");

    /// <inheritdoc/>
    public Task SaveState(EventSequenceState state) => throw new ProductionEventLogIsReadOnly("saving the state of the sequence");

    /// <inheritdoc/>
    public Task<EventCount> GetCount(EventSequenceNumber? lastEventSequenceNumber = null, IEnumerable<EventType>? eventTypes = null, IEnumerable<Tag>? tags = null) =>
        production.GetCount(lastEventSequenceNumber, eventTypes, tags);

    /// <inheritdoc/>
    public Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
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
        Subject? subject = null) =>
        throw new ProductionEventLogIsReadOnly("appending");

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendMany(IEnumerable<EventToAppendToStorage> events) =>
        throw new ProductionEventLogIsReadOnly("appending");

    /// <inheritdoc/>
    public Task Revise(EventSequenceNumber sequenceNumber, EventType eventType, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred, ExpandoObject content, EventHash hash) =>
        throw new ProductionEventLogIsReadOnly("revising an event");

    /// <inheritdoc/>
    public Task<AppendedEvent> Redact(EventSequenceNumber sequenceNumber, RedactionReason reason, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred) =>
        throw new ProductionEventLogIsReadOnly("redacting an event");

    /// <inheritdoc/>
    public Task<IEnumerable<EventType>> Redact(EventSourceId eventSourceId, RedactionReason reason, IEnumerable<EventType>? eventTypes, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred) =>
        throw new ProductionEventLogIsReadOnly("redacting events");

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetHeadSequenceNumber(IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null) =>
        production.GetHeadSequenceNumber(eventTypes, eventSourceId);

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetTailSequenceNumber(
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = null,
        EventStreamId? eventStreamId = null,
        EventStreamType? eventStreamType = null) =>
        production.GetTailSequenceNumber(eventTypes, eventSourceId, eventSourceType, eventStreamId, eventStreamType);

    /// <inheritdoc/>
    public Task<TailEventSequenceNumbers> GetTailSequenceNumbers(IEnumerable<EventType> eventTypes) => production.GetTailSequenceNumbers(eventTypes);

    /// <inheritdoc/>
    public Task<IImmutableDictionary<EventType, EventSequenceNumber>> GetTailSequenceNumbersForEventTypes(IEnumerable<EventType> eventTypes) =>
        production.GetTailSequenceNumbersForEventTypes(eventTypes);

    /// <inheritdoc/>
    public Task<EventSequenceNumber> GetNextSequenceNumberGreaterOrEqualThan(EventSequenceNumber sequenceNumber, IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null) =>
        production.GetNextSequenceNumberGreaterOrEqualThan(sequenceNumber, eventTypes, eventSourceId);

    /// <inheritdoc/>
    public Task<bool> HasEventsFor(EventSourceId eventSourceId) => production.HasEventsFor(eventSourceId);

    /// <inheritdoc/>
    public async Task<Catch<Option<AppendedEvent>>> TryGetLastEventBefore(EventTypeId eventTypeId, EventSourceId eventSourceId, EventSequenceNumber currentSequenceNumber)
    {
        var result = await production.TryGetLastEventBefore(eventTypeId, eventSourceId, currentSequenceNumber);
        return result.Match<Catch<Option<AppendedEvent>>>(
            found => found.TryGetValue(out var @event) ? (Option<AppendedEvent>)AsCopy(@event) : Option<AppendedEvent>.None(),
            exception => exception);
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> GetEventAt(EventSequenceNumber sequenceNumber) => AsCopy(await production.GetEventAt(sequenceNumber));

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StoredEventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default) =>
        [.. (await production.GetMetadataAt(sequenceNumbers, cancellationToken)).Select(AsCopy)];

    /// <inheritdoc/>
    public async Task<Option<AppendedEvent>> TryGetLastInstanceOfAny(EventSourceId eventSourceId, IEnumerable<EventTypeId> eventTypes) =>
        AsCopy(await production.TryGetLastInstanceOfAny(eventSourceId, eventTypes));

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<EventSourceId, IReadOnlyList<AppendedEvent>>> GetInstancesOfAnyInRange(
        IEnumerable<EventSourceId> eventSourceIds,
        IEnumerable<EventTypeId> eventTypes,
        EventSequenceNumber from,
        EventSequenceNumber upTo,
        CancellationToken cancellationToken = default) =>
        (await production.GetInstancesOfAnyInRange(eventSourceIds, eventTypes, from, upTo, cancellationToken))
            .ToDictionary(_ => _.Key, _ => (IReadOnlyList<AppendedEvent>)[.. _.Value.Select(AsCopy)]);

    /// <inheritdoc/>
    public async Task<IReadOnlyDictionary<EventSourceId, Option<AppendedEvent>>> GetLastInstancesOfAny(IEnumerable<EventSourceId> eventSourceIds, IEnumerable<EventTypeId> eventTypes) =>
        (await production.GetLastInstancesOfAny(eventSourceIds, eventTypes)).ToDictionary(_ => _.Key, _ => AsCopy(_.Value));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetFromSequenceNumberWithHistory(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetFromSequenceNumberWithHistory(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetWindow(EventSequenceNumber from, EventSequenceNumber until, int limit, bool descending, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetWindow(from, until, limit, descending, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetRange(start, end, eventSourceId, eventTypes, tags, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetRangeWithHistory(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetRangeWithHistory(start, end, eventSourceId, eventTypes, tags, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> ReadBackAppend(EventSequenceNumber first, EventSequenceNumber last, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.ReadBackAppend(first, last, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId, IEnumerable<EventType>? eventTypes, IEnumerable<Tag>? tags, EventSourceType? eventSourceType, EventStreamType? eventStreamType, CancellationToken cancellationToken) =>
        new MirroredEventCursor(await production.GetRange(start, end, eventSourceId, eventTypes, tags, eventSourceType, eventStreamType, cancellationToken));

    /// <inheritdoc/>
    public async Task<IEventCursor> GetEventsWithLimit(
        EventSequenceNumber start,
        int limit,
        EventSourceId? eventSourceId = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = default,
        IEnumerable<Tag>? tags = default,
        CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetEventsWithLimit(start, limit, eventSourceId, eventStreamType, eventStreamId, eventTypes, tags, cancellationToken));

    /// <inheritdoc/>
    public Task<EventCount> GetCountMatching(EventSequenceQueryCriteria criteria) => production.GetCountMatching(criteria);

    /// <inheritdoc/>
    public async Task<IEventCursor> GetPage(EventSequenceQueryCriteria criteria, int skip, int take, EventSequenceQuerySort? sort = null, CancellationToken cancellationToken = default) =>
        new MirroredEventCursor(await production.GetPage(criteria, skip, take, sort, cancellationToken));

    /// <inheritdoc/>
    public Task<IEnumerable<HistogramBucket>> GetHistogram(
        HistogramResolution resolution,
        EventSequenceQueryCriteria criteria,
        TimeSpan? maximumDuration = null,
        CancellationToken cancellationToken = default) =>
        production.GetHistogram(resolution, criteria, maximumDuration, cancellationToken);

    /// <inheritdoc/>
    public Task ReplaceGenerationContent(EventSequenceNumber sequenceNumber, IDictionary<EventTypeGeneration, ExpandoObject> content) =>
        production.ReplaceGenerationContent(sequenceNumber, content);

    /// <inheritdoc/>
    public Task<StoredEventGenerations?> GetStoredGenerations(EventSequenceNumber sequenceNumber) => production.GetStoredGenerations(sequenceNumber);

    /// <inheritdoc/>
    public Task<bool> TryAddGenerations(StoredEventGenerations observed, IEnumerable<GenerationToAdd> generations) => production.TryAddGenerations(observed, generations);

    static StoredEventMetadata AsCopy(StoredEventMetadata metadata) =>
        BranchProvenance.IsMirrored(metadata.Causation)
            ? metadata
            : metadata with { Causation = [.. metadata.Causation, BranchProvenance.ForMirror(metadata.SequenceNumber, metadata.Occurred)] };

    static Option<AppendedEvent> AsCopy(Option<AppendedEvent> found) =>
        found.TryGetValue(out var @event) ? (Option<AppendedEvent>)AsCopy(@event) : Option<AppendedEvent>.None();
}
