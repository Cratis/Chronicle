// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Arc.Queries;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Shared logic behind every event sequence read - paging through storage and releasing compliance-protected
/// content - so <see cref="AppendedEvent"/> and <see cref="ExportedEvent"/> do not each carry their own copy.
/// </summary>
internal static class EventSequenceQuerying
{
    /// <summary>
    /// Queries events with storage paging and updates the total number of matching events in the query context.
    /// </summary>
    /// <param name="storage">The event storage.</param>
    /// <param name="eventCompliance">The compliance release service.</param>
    /// <param name="jsonSerializerOptions">The JSON serializer options.</param>
    /// <param name="queryContextManager">The paging and sorting context.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="criteria">The criteria to narrow by.</param>
    /// <returns>The matching page of events.</returns>
    internal static async Task<IEnumerable<AppendedEvent>> QueryEvents(
        IStorage storage,
        IEventCompliance eventCompliance,
        JsonSerializerOptions jsonSerializerOptions,
        IQueryContextManager queryContextManager,
        string eventStore,
        string @namespace,
        string eventSequenceId,
        EventSequenceQueryCriteria criteria)
    {
        var queryContext = queryContextManager.Current;
        var paging = queryContext.Paging;
        var (sortBy, descending) = EventSequenceQuerySortByParser.From(queryContext.Sorting);
        var (events, totalCount) = await QueryPage(
            storage,
            eventCompliance,
            eventStore,
            @namespace,
            eventSequenceId,
            criteria,
            paging.IsPaged ? paging.Page * paging.Size : 0,
            paging.IsPaged ? paging.Size : int.MaxValue,
            new EventSequenceQuerySort(sortBy, descending),
            normalizeForClient: true);

        // Paging is over the events matching the criteria, not over the whole sequence.
        queryContext.TotalItems = (int)totalCount;

        return events.ToApi(jsonSerializerOptions);
    }

    /// <summary>
    /// Reads a page of events matching criteria from an event sequence, with PII content released.
    /// </summary>
    /// <param name="storage">The <see cref="IStorage"/> to read from.</param>
    /// <param name="eventCompliance">The <see cref="IEventCompliance"/> to release PII content with.</param>
    /// <param name="eventStore">The event store the sequence belongs to.</param>
    /// <param name="namespace">The namespace within the event store.</param>
    /// <param name="eventSequenceId">The event sequence to read.</param>
    /// <param name="criteria">The <see cref="EventSequenceQueryCriteria"/> narrowing the read.</param>
    /// <param name="skip">The number of matching events to skip.</param>
    /// <param name="take">The number of matching events to take.</param>
    /// <param name="sort">How the page is ordered.</param>
    /// <param name="normalizeForClient">Whether the result is an interactive client response rather than a data export.</param>
    /// <returns>The matching events for the page, with the total count of events matching the criteria.</returns>
    internal static async Task<(IEnumerable<Concepts.Events.AppendedEvent> Events, ulong TotalCount)> QueryPage(
        IStorage storage,
        IEventCompliance eventCompliance,
        string eventStore,
        string @namespace,
        string eventSequenceId,
        EventSequenceQueryCriteria criteria,
        int skip,
        int take,
        EventSequenceQuerySort sort,
        bool normalizeForClient = false)
    {
        var narrowed = await OutboxEventTypeQueryFilter.Narrow(storage, eventStore, eventSequenceId, criteria);
        if (narrowed is null)
        {
            return ([], 0);
        }

        criteria = narrowed;
        var eventSequence = storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(eventSequenceId);
        var totalCount = await eventSequence.GetCountMatching(criteria);

        var appendedEvents = new List<Concepts.Events.AppendedEvent>();
        using (var cursor = await eventSequence.GetPage(criteria, skip, take, sort))
        {
            while (await cursor.MoveNext())
            {
                appendedEvents.AddRange(cursor.Current);
            }
        }

        var released = await ReleaseCompliance(appendedEvents, storage, eventStore, eventCompliance, normalizeForClient);
        return (released, totalCount);
    }

    /// <summary>
    /// Gets time buckets for the matching events.
    /// </summary>
    /// <param name="storage">The event storage.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="resolution">The bucket resolution.</param>
    /// <param name="criteria">The criteria to narrow by.</param>
    /// <param name="budget">The histogram bucket and time limits.</param>
    /// <param name="timeProvider">The clock used for the implicit upper bound and aggregation deadline.</param>
    /// <returns>Nonempty buckets, ordered by time, and the effective window.</returns>
    /// <exception cref="TimeoutException">The histogram aggregation exceeded its time budget.</exception>
    internal static async Task<SequenceHistogramWindow> Histogram(
        IStorage storage,
        string eventStore,
        string @namespace,
        string eventSequenceId,
        HistogramResolution resolution,
        EventSequenceQueryCriteria criteria,
        Histograms budget,
        TimeProvider timeProvider)
    {
        var to = (criteria.OccurredTo ?? timeProvider.GetUtcNow()).ToUniversalTime();
        var earliest = EarliestHistogramStart(to, resolution, budget.MaximumBuckets);
        var from = criteria.OccurredFrom is { } requestedFrom && requestedFrom > earliest ? requestedFrom.ToUniversalTime() : earliest;
        var wasClamped = criteria.OccurredFrom != from || criteria.OccurredTo is null;
        if (from >= to)
        {
            return new([], from, to, wasClamped);
        }

        var narrowed = await OutboxEventTypeQueryFilter.Narrow(storage, eventStore, eventSequenceId, criteria with { OccurredFrom = from, OccurredTo = to });
        if (narrowed is null)
        {
            return new([], from, to, wasClamped);
        }

        var duration = TimeSpan.FromSeconds(budget.TimeoutSeconds);
        using var timeout = new CancellationTokenSource(duration, timeProvider);
        var eventSequence = storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(eventSequenceId);
        try
        {
            var buckets = await eventSequence.GetHistogram(resolution, narrowed, duration, timeout.Token).WaitAsync(timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            return new(
                buckets.Select(_ => new SequenceHistogramBucket(_.Occurred, SequenceHistogramBucket.EndOf(_.Occurred, resolution), _.Count)).ToArray(),
                from,
                to,
                wasClamped);
        }
        catch (Exception exception) when (exception is TimeoutException || (exception is OperationCanceledException && timeout.IsCancellationRequested))
        {
            throw new TimeoutException($"The event sequence histogram exceeded its {budget.TimeoutSeconds}-second time budget. Narrow the occurrence range and try again.", exception);
        }
    }

    /// <summary>
    /// Reads every event from a specific sequence number onward, optionally narrowed to an event source, event
    /// stream, and event types, with PII content released.
    /// </summary>
    /// <param name="storage">The <see cref="IStorage"/> to read from.</param>
    /// <param name="eventCompliance">The <see cref="IEventCompliance"/> to release PII content with.</param>
    /// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> content is serialized with.</param>
    /// <param name="largeReadWarnings">The large unpaged reply warning service.</param>
    /// <param name="operation">The query operation.</param>
    /// <param name="eventStore">Event store to read from.</param>
    /// <param name="namespace">Namespace to read from.</param>
    /// <param name="eventSequenceId">Event sequence to read from.</param>
    /// <param name="fromEventSequenceNumber">The sequence number to start reading from, inclusive.</param>
    /// <param name="eventSourceId">Optional event source to narrow to.</param>
    /// <param name="eventTypeIds">Optional comma separated event type identifiers to narrow to.</param>
    /// <param name="eventStreamType">Optional event stream type to narrow to.</param>
    /// <param name="eventStreamId">Optional event stream to narrow to.</param>
    /// <param name="eventSourceType">Optional event source type to narrow to.</param>
    /// <param name="reportErasure">Whether to report confirmed erased paths in current content.</param>
    /// <returns>Every matching event, unpaged.</returns>
    internal static async Task<IEnumerable<AppendedEvent>> ReadFromSequenceNumber(
        IStorage storage,
        IEventCompliance eventCompliance,
        JsonSerializerOptions jsonSerializerOptions,
        ILargeReadWarnings largeReadWarnings,
        string operation,
        string eventStore,
        string @namespace,
        string eventSequenceId,
        Concepts.Events.EventSequenceNumber fromEventSequenceNumber,
        string? eventSourceId = default,
        string? eventTypeIds = default,
        string? eventStreamType = default,
        string? eventStreamId = default,
        string? eventSourceType = default,
        bool reportErasure = false)
    {
        var eventSequence = storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(eventSequenceId);

        Concepts.Events.EventSourceId? resolvedEventSourceId = null;
        if (EventSequenceQueryCriteriaFactory.Trimmed(eventSourceId) is { } trimmedEventSourceId)
        {
            resolvedEventSourceId = trimmedEventSourceId;
        }

        Concepts.Events.EventSourceType? resolvedEventSourceType = null;
        if (EventSequenceQueryCriteriaFactory.Trimmed(eventSourceType) is { } trimmedEventSourceType)
        {
            resolvedEventSourceType = trimmedEventSourceType;
        }

        Concepts.Events.EventStreamType? resolvedEventStreamType = null;
        if (EventSequenceQueryCriteriaFactory.Trimmed(eventStreamType) is { } trimmedEventStreamType)
        {
            resolvedEventStreamType = trimmedEventStreamType;
        }

        Concepts.Events.EventStreamId? resolvedEventStreamId = null;
        if (EventSequenceQueryCriteriaFactory.Trimmed(eventStreamId) is { } trimmedEventStreamId)
        {
            resolvedEventStreamId = trimmedEventStreamId;
        }

        var appendedEvents = new List<Concepts.Events.AppendedEvent>();
        using (var cursor = await eventSequence.GetFromSequenceNumberWithHistory(
            fromEventSequenceNumber,
            resolvedEventSourceId,
            resolvedEventSourceType,
            resolvedEventStreamType,
            resolvedEventStreamId,
            EventSequenceQueryCriteriaFactory.SplitEventTypes(eventTypeIds)))
        {
            while (await cursor.MoveNext())
            {
                appendedEvents.AddRange(cursor.Current);
            }
        }

        var released = await ReleaseCompliance(appendedEvents, storage, eventStore, (events, schemas) => eventCompliance.ReleaseForClientRead(events, schemas, reportErasure));
        var reply = released.Select(e => e.ToApi(jsonSerializerOptions)).ToArray();
        largeReadWarnings.Check(
            operation,
            eventStore,
            @namespace,
            eventSequenceId,
            fromEventSequenceNumber,
            reply,
            resolvedEventSourceId is not null,
            !string.IsNullOrWhiteSpace(eventTypeIds));
        return reply;
    }

    /// <summary>
    /// Reads a bounded window with one lookahead event and releases only the returned page's content.
    /// </summary>
    /// <param name="storage">The storage provider.</param>
    /// <param name="eventCompliance">The compliance release service.</param>
    /// <param name="jsonSerializerOptions">The JSON serializer options.</param>
    /// <param name="eventStore">The event store.</param>
    /// <param name="namespace">The namespace.</param>
    /// <param name="eventSequenceId">The sequence.</param>
    /// <param name="from">The inclusive start in read order, or null for the beginning or tail.</param>
    /// <param name="count">The page size, between 1 and 1000.</param>
    /// <param name="backward">Whether to read newest first.</param>
    /// <param name="until">The inclusive stop in read order, or null for no bound.</param>
    /// <param name="criteria">The filters applied in storage.</param>
    /// <param name="eventStreamId">The optional event stream identifier.</param>
    /// <returns>The page in read order and the next inclusive start when more matching events exist.</returns>
    /// <exception cref="InvalidEventSequencePage">The count is outside 1..1000 or a supplied bound is a special sequence number.</exception>
    internal static async Task<EventSequencePage> ReadWindow(
        IStorage storage,
        IEventCompliance eventCompliance,
        JsonSerializerOptions jsonSerializerOptions,
        string eventStore,
        string @namespace,
        string eventSequenceId,
        ulong? from,
        int count,
        bool backward,
        ulong? until,
        EventSequenceQueryCriteria criteria,
        string? eventStreamId)
    {
        if (count is < 1 or > 1000)
        {
            throw new InvalidEventSequencePage("The page count must be between 1 and 1000.");
        }

        if ((from is { } start && !((Concepts.Events.EventSequenceNumber)start).IsActualValue) ||
            (until is { } stop && !((Concepts.Events.EventSequenceNumber)stop).IsActualValue))
        {
            throw new InvalidEventSequencePage("The page bounds must be actual event sequence numbers.");
        }

        var lower = backward ? until ?? Concepts.Events.EventSequenceNumber.First.Value : from ?? Concepts.Events.EventSequenceNumber.First.Value;
        var upper = backward ? from ?? long.MaxValue : until ?? long.MaxValue;
        var sequence = storage.GetEventStore(eventStore).GetNamespace(@namespace).GetEventSequence(eventSequenceId);
        using var cursor = await sequence.GetWindow(
            lower,
            upper,
            count + 1,
            backward,
            criteria.EventSourceId,
            criteria.EventSourceType,
            criteria.EventStreamType,
            eventStreamId is null ? null : (Concepts.Events.EventStreamId)eventStreamId,
            criteria.EventTypes,
            criteria.Tags);
        var window = new List<Concepts.Events.AppendedEvent>(count + 1);
        while (window.Count <= count && await cursor.MoveNext())
        {
            window.AddRange(cursor.Current.Take(count + 1 - window.Count));
        }

        var returned = window.Take(count).ToArray();
        var released = await ReleaseCompliance(returned, storage, eventStore, eventCompliance, normalizeForClient: true);
        ulong? next = null;
        if (window.Count > count)
        {
            var last = returned[^1].Context.SequenceNumber.Value;
            next = backward ? last - 1 : last + 1;
        }

        return new(released.ToApi(jsonSerializerOptions), next);
    }

    /// <summary>
    /// Releases PII content in a collection of events, using each event's own schema.
    /// </summary>
    /// <param name="events">The events to release.</param>
    /// <param name="storage">The <see cref="IStorage"/> to read event type schemas from.</param>
    /// <param name="eventStore">The event store the events belong to.</param>
    /// <param name="eventCompliance">The <see cref="IEventCompliance"/> to release with.</param>
    /// <param name="normalizeForClient">Whether to normalize the released values for a client response.</param>
    /// <returns>The events, with PII content decrypted where applicable.</returns>
    internal static Task<IEnumerable<Concepts.Events.AppendedEvent>> ReleaseCompliance(
        IEnumerable<Concepts.Events.AppendedEvent> events,
        IStorage storage,
        string eventStore,
        IEventCompliance eventCompliance,
        bool normalizeForClient = false) => ReleaseCompliance(
            events,
            storage,
            eventStore,
            normalizeForClient ? (batch, schemas) => eventCompliance.ReleaseForClientRead(batch, schemas) : eventCompliance.ReleaseForPublicRead);

    static DateTimeOffset EarliestHistogramStart(DateTimeOffset to, HistogramResolution resolution, int maximumBuckets)
    {
        // Count the partial bucket at the upper edge, but not the bucket starting exactly at an exclusive bound.
        var lastBucket = HistogramResolutions.Truncate(to == DateTimeOffset.MinValue ? to : to.AddTicks(-1), resolution);
        var earlierBuckets = maximumBuckets - 1;
        if (resolution == HistogramResolution.Month)
        {
            var availableMonths = ((lastBucket.Year - 1) * 12) + lastBucket.Month - 1;
            return lastBucket.AddMonths(-Math.Min(earlierBuckets, availableMonths));
        }

        var bucketTicks = (SequenceHistogramBucket.EndOf(DateTimeOffset.MinValue, resolution) - DateTimeOffset.MinValue).Ticks;
        return lastBucket.AddTicks(-Math.Min(earlierBuckets, lastBucket.Ticks / bucketTicks) * bucketTicks);
    }

    static async Task<IEnumerable<Concepts.Events.AppendedEvent>> ReleaseCompliance(
        IEnumerable<Concepts.Events.AppendedEvent> events,
        IStorage storage,
        string eventStore,
        Func<IEnumerable<Concepts.Events.AppendedEvent>, IDictionary<Concepts.Events.EventType, EventTypeSchema>, Task<Concepts.Events.AppendedEvent[]>> release)
    {
        var materialized = events as ICollection<Concepts.Events.AppendedEvent> ?? events.ToList();
        var schemasByEventType = new Dictionary<Concepts.Events.EventType, EventTypeSchema>();
        await storage.GetEventStore(eventStore).EventTypes.EnsureSchemasFor(schemasByEventType, materialized);
        return await release(materialized, schemasByEventType);
    }
}
