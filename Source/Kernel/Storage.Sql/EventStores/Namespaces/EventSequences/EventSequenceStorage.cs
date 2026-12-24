// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Dynamic;
using System.Linq.Expressions;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sql.EventStores.Occurrences;
using Cratis.Monads;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

/// <summary>
/// Represents the implementation of <see cref="IEventSequenceStorage"/> for SQL.
/// </summary>
/// <param name="eventStore">The event store name.</param>
/// <param name="namespace">The namespace name.</param>
/// <param name="eventSequenceId">The identifier for the event sequence.</param>
/// <param name="database">The <see cref="IDatabase"/> for storage operations.</param>
/// <param name="identityStorage">The <see cref="IIdentityStorage"/> for managing identities.</param>
/// <param name="logger">The <see cref="ILogger{EventSequenceStorage}"/> for logging.</param>
/// <param name="eventTypesStorage">The shared event type storage.</param>
/// <param name="converter">The schema-aware content converter.</param>
public partial class EventSequenceStorage(
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    EventSequenceId eventSequenceId,
    IDatabase database,
    IIdentityStorage identityStorage,
    ILogger<EventSequenceStorage> logger,
    Chronicle.Storage.EventTypes.IEventTypesStorage eventTypesStorage,
    Json.IExpandoObjectConverter converter) : IEventSequenceStorage, IEventPublicationStorage, IAppendWithSchedulesStorage
{
    readonly SqlStorageTelemetry _telemetry = SqlStorageTelemetry.For(database);

    /// <inheritdoc/>
    public bool SupportsRevisionTracking => false;

    /// <summary>
    /// Truncate a <see cref="DateTimeOffset"/> to microsecond precision (10 .NET ticks).
    /// </summary>
    /// <param name="value">The value to truncate.</param>
    /// <returns>The truncated <see cref="DateTimeOffset"/> with the same offset.</returns>
    /// <remarks>
    /// PostgreSQL's <c language="csharp">timestamp</c> stores microsecond precision and drops the lower .NET
    /// tick digit on write. Applying it on append keeps the value the projection observes
    /// equal to what GetForEventSourceIdAndEventTypes returns later, so specs that compare
    /// event.Occurred.Ticks to a projected value do not flake when DateTime.UtcNow happens
    /// to land off a microsecond boundary.
    /// </remarks>
    public static DateTimeOffset TruncateToMicrosecond(DateTimeOffset value) =>
        new(value.Ticks - (value.Ticks % (TimeSpan.TicksPerMillisecond / 1000)), value.Offset);

    /// <inheritdoc/>
    public string SerializeContentForVerification(ExpandoObject content, JsonSchema schema) => EventEntryConverter.SerializeContent(content);

    /// <inheritdoc/>
    public Task EnsureIndexes() => Task.CompletedTask;

    /// <inheritdoc/>
    public async Task<Chronicle.Storage.EventSequences.EventSequenceState> GetState()
    {
        await using var scope = await database.Namespace(eventStore, @namespace);

        var entry = await EventSequenceStateQueries.Get(scope.DbContext, eventSequenceId.Value);
        if (entry is null)
        {
            return new Chronicle.Storage.EventSequences.EventSequenceState();
        }

        return EventSequenceStateConverter.ToEventSequenceState(entry);
    }

    /// <inheritdoc/>
    public async Task SaveState(Chronicle.Storage.EventSequences.EventSequenceState state)
    {
        await using var scope = await database.Namespace(eventStore, @namespace);
        var entry = EventSequenceStateConverter.ToEventSequenceStateEntry(state, eventSequenceId);
        await scope.DbContext.EventSequences.Upsert(entry);
    }

    /// <inheritdoc/>
    public async Task<EventCount> GetCount(EventSequenceNumber? lastEventSequenceNumber = null, IEnumerable<EventType>? eventTypes = null, IEnumerable<Tag>? tags = null)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var query = scope.DbContext.Events.AsQueryable();
        if (lastEventSequenceNumber is not null)
        {
            var lastSeqNumValue = lastEventSequenceNumber.Value;
            query = query.Where(e => e.SequenceNumber <= lastSeqNumValue);
        }

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        query = ApplyTagsFilter(query, tags);

        return await query.CountAsync();
    }

    /// <inheritdoc/>
    public async Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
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
        await Append(sequenceNumber, eventSourceType, eventSourceId, eventStreamType, eventStreamId, eventType, correlationId, causation, causedByChain, tags, occurred, content, contentHashes, subject, []);

    /// <inheritdoc/>
    public async Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> Append(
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
        var writeIssued = false;
        var committed = false;
        try
        {
            await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

            // Truncate to the precision the database will actually preserve so the value the
            // projection observes (via the returned AppendedEvent) round-trips byte-identical
            // with what GetForEventSourceIdAndEventTypes returns later. PostgreSQL truncates
            // .NET 100ns ticks to microseconds; without this, the read-back drops the lower
            // tick digit while the projection's read-model JSON retains it, and any spec that
            // compares event.Occurred.Ticks to the projected value (e.g. FromEvery setting
            // LastUpdated from the EventContext) flakes whenever DateTime.UtcNow happens to
            // sit off a microsecond boundary. The cap is microsecond because that is the
            // narrowest precision a Chronicle-supported relational provider preserves; SQLite
            // (TEXT) and MSSQL (datetime2) keep more precision but stay correct under the
            // tighter cap.
            occurred = TruncateToMicrosecond(occurred);

            // Existence only: a member-init projection here costs ~2 KB of query-pipeline allocation per append.
            var seqNumValue = sequenceNumber.Value;
            if (await scope.DbContext.Events.AnyAsync(e => e.SequenceNumber == seqNumValue))
            {
                return new DuplicateEventSequenceNumber(await GetNextAvailableSequenceNumber(scope));
            }

            var eventEntry = EventEntryConverter.ToEventEntry(
                sequenceNumber,
                eventSourceType,
                eventSourceId,
                eventStreamType,
                eventStreamId,
                eventType,
                correlationId,
                causation,
                causedByChain,
                tags,
                occurred,
                content,
                contentHashes,
                subject?.IsSet == true ? subject : null);

            scope.DbContext.Events.Add(eventEntry);
            scope.DbContext.NamedTags.AddRange(namedTags.Select((tag, position) => NamedTagEntry.From(eventSequenceId.Value, sequenceNumber.Value, position, tag)));
            await CommitOnce(scope.DbContext, null, () => writeIssued = true, CancellationToken.None);
            committed = true;

            var returnContent = content.TryGetValue(eventType.Generation, out var value) ? value : content.Values.FirstOrDefault() ?? new ExpandoObject();

            var eventHash = contentHashes.TryGetValue(eventType.Generation, out var hash) ? hash : EventHash.NotSet;

            var resolvedSubject = subject?.IsSet == true ? subject : new Subject(eventSourceId.Value);
            var eventContext = new EventContext(
                eventType,
                eventSourceType,
                eventSourceId,
                eventStreamType,
                eventStreamId,
                sequenceNumber,
                occurred,
                eventStore,
                @namespace,
                correlationId,
                causation,
                await identityStorage.GetFor(causedByChain),
                tags,
                eventHash,
                Subject: resolvedSubject)
            { NamedTags = namedTags, AppendedGeneration = eventType.Generation };

            var generationalContent = EventEntryConverter.BuildGenerationalContent(content);
            return new AppendedEvent(eventContext, returnContent)
            {
                GenerationalContent = generationalContent,
                GenerationalHashes = contentHashes.ToDictionary(_ => (int)_.Key.Value, _ => _.Value)
            };
        }
        catch (DbUpdateException error) when (!committed && error.IsUniqueViolation())
        {
            // The named tags of a competing event can collide before the event itself does, so an occupied slot decides.
            if (error.IsSequenceNumberUniqueViolation(eventSequenceId.Value) == true || await HasEventAt(sequenceNumber))
            {
                return new DuplicateEventSequenceNumber((await GetTailSequenceNumber()).Next());
            }
            logger.FailedToAppendEvent(error, sequenceNumber, eventSequenceId);
            throw new EventsNotCommitted(error);
        }
        catch (Exception error) when (!committed && StorageWriteConflicts.IsTransactionConflict(error))
        {
            logger.FailedToAppendEvent(error, sequenceNumber, eventSequenceId);
            throw new EventsNotCommitted(error);
        }
        catch (Exception ex)
        {
            logger.FailedToAppendEvent(ex, sequenceNumber, eventSequenceId);
            if (!writeIssued) throw new EventsNotCommitted(ex);
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task Revise(
        EventSequenceNumber sequenceNumber,
        EventType eventType,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        DateTimeOffset occurred,
        ExpandoObject content,
        EventHash hash)
    {
        var revision = new EventRevisionEntry(eventType.Generation.Value, correlationId.Value, causation.ToArray(), causedByChain.Select(_ => _.Value).ToArray(), occurred, EventEntryConverter.SerializeContent(content), hash.Value);
        await ReviseWithHistory(sequenceNumber, eventType.Generation, content, revision);
    }

    /// <inheritdoc/>
    public async Task ReplaceGenerationContent(EventSequenceNumber sequenceNumber, IDictionary<EventTypeGeneration, ExpandoObject> content)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var seqNumReplace = sequenceNumber.Value;
        var eventEntry = await scope.DbContext.Events.FirstAsync(e => e.SequenceNumber == seqNumReplace);
        EventEntryConverter.ReplaceAllGenerationContent(eventEntry, content);
        scope.DbContext.Events.Update(eventEntry);
        await scope.DbContext.SaveChangesAsync();
    }

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendMany(IEnumerable<EventToAppendToStorage> events) =>
        AppendManyWithNamedTags(events);

    /// <inheritdoc/>
    public async Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendManyWithNamedTags(IEnumerable<EventToAppendToStorage> events)
    {
        var result = await AppendBatch(events, false);
        return result.TryGetResult(out var appended) ? Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>.Success(appended) : result.GetError().AsT0;
    }

    /// <inheritdoc/>
    public async Task<IEventCursor> ReadBackAppend(EventSequenceNumber first, EventSequenceNumber last, CancellationToken cancellationToken = default)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        // A fresh scope reads committed rows, never a tracked attempted insert.
        var firstValue = first.Value;
        var lastValue = last.Value;
        var entries = await scope.DbContext.Events.AsNoTracking().Where(e => e.SequenceNumber >= firstValue && e.SequenceNumber <= lastValue)
            .OrderBy(e => e.SequenceNumber).WithoutHistory().ToListAsync(cancellationToken);
        var events = new List<AppendedEvent>();
        foreach (var entry in entries) events.Add(await ToAppendedEvent(entry, scope));
        return new MaterializedEventCursor(events)
        {
            ReadBatchMetrics = EventReadBatchMetrics.Kernel,
            ReadOperation = nameof(ReadBackAppend),
            StorageKind = EventReadBatchMetrics.Sql
        };
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> Redact(EventSequenceNumber sequenceNumber, RedactionReason reason, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var seqNumRedact = sequenceNumber.Value;
        var eventEntry = await scope.DbContext.Events.FirstAsync(e => e.SequenceNumber == seqNumRedact);

        // If the event has already been redacted (either by an earlier call or by a racing
        // caller — e.g. the kernel's EventSequencesReactor reacting to the same
        // EventRedactionRequested system event), return the AppendedEvent with EventType ==
        // Redaction so the upstream caller in EventSequence.Redact can skip the duplicate
        // RewindPartitionForAffectedObservers. Doing the duplicate rewind would replay any
        // observer subscribed to EventRedacted for a redaction that was already applied and
        // already triggered its own rewind, producing duplicate EventRedacted notifications.
        if (eventEntry.Type == GlobalEventTypes.Redaction)
        {
            if (ClearLeftoverHistory(eventEntry))
            {
                scope.DbContext.Events.Update(eventEntry);
                await scope.DbContext.SaveChangesAsync();
            }

            return await BuildAppendedEventFromRedactionEntry(eventEntry, scope);
        }

        // Capture the original event type BEFORE we overwrite it. The kernel uses the
        // returned AppendedEvent's event type to find which observers must replay the
        // affected partition (RewindPartitionForAffectedObservers), so it must be the
        // pre-redaction type — observers subscribe to the original type, not the synthetic
        // Redaction marker that replaces it in storage. This matches the MongoDB behavior.
        var originalEventType = EventEntryConverter.GetEventType(eventEntry);
        var redactionContent = EventEntryConverter.CreateRedactionContent(eventEntry, reason);

        eventEntry.Type = GlobalEventTypes.Redaction;
        eventEntry.Occurred = occurred;
        eventEntry.CorrelationId = correlationId.ToString();
        eventEntry.Causation = EventEntryConverter.SerializeCausation(causation);
        eventEntry.CausedBy = EventEntryConverter.SerializeCausedBy(causedByChain);
        eventEntry.Content = redactionContent;
        eventEntry.ContentHashes = string.Empty;
        eventEntry.RevisedGeneration = null;
        eventEntry.OriginalContent = null;
        eventEntry.Revisions = null;

        scope.DbContext.Events.Update(eventEntry);
        await scope.DbContext.SaveChangesAsync();

        // Return the AppendedEvent with the ORIGINAL event type so the kernel can route
        // the replay to the right observers. Content is the now-stored redaction marker,
        // but metadata carries the original type for routing — main's ToAppendedEvent
        // helper would read the synthetic Redaction marker that just replaced it and
        // route to the wrong observer set.
        var content = EventEntryConverter.GetContentForGeneration(eventEntry, EventTypeGeneration.First);
        var eventCausation = EventEntryConverter.GetCausation(eventEntry);
        var eventCausedBy = EventEntryConverter.GetCausedBy(eventEntry);

        var eventMetadata = new EventContext(
            originalEventType,
            eventEntry.EventSourceType,
            eventEntry.EventSourceId,
            eventEntry.EventStreamType,
            eventEntry.EventStreamId,
            new EventSequenceNumber(eventEntry.SequenceNumber),
            eventEntry.Occurred,
            eventStore,
            @namespace,
            new CorrelationId(Guid.Parse(eventEntry.CorrelationId)),
            eventCausation,
            await identityStorage.GetFor(eventCausedBy),
            [],
            EventHash.NotSet,
            Subject: EventEntryConverter.GetSubject(eventEntry))
        {
            NamedTags = NamedTagEntries.At(await NamedTagEntries.LoadFor(scope.DbContext, eventSequenceId.Value, [eventEntry.SequenceNumber]), eventEntry.SequenceNumber)
        };

        return new AppendedEvent(eventMetadata, content);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventType>> Redact(EventSourceId eventSourceId, RedactionReason reason, IEnumerable<EventType>? eventTypes, CorrelationId correlationId, IEnumerable<Causation> causation, IEnumerable<IdentityId> causedByChain, DateTimeOffset occurred)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var query = scope.DbContext.Events.WhereEventSource(scope.DbContext, eventSourceId);

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        var eventsToRedact = await query.ToListAsync();
        var affectedEventTypes = new HashSet<EventType>();

        foreach (var eventEntry in eventsToRedact)
        {
            if (eventEntry.Type == GlobalEventTypes.Redaction)
            {
                if (ClearLeftoverHistory(eventEntry))
                {
                    scope.DbContext.Events.Update(eventEntry);
                }

                continue;
            }

            var originalEventType = EventEntryConverter.GetEventType(eventEntry);
            affectedEventTypes.Add(originalEventType);

            var redactionContent = EventEntryConverter.CreateRedactionContent(eventEntry, reason);

            eventEntry.Type = GlobalEventTypes.Redaction;
            eventEntry.Occurred = occurred;
            eventEntry.CorrelationId = correlationId.ToString();
            eventEntry.Causation = EventEntryConverter.SerializeCausation(causation);
            eventEntry.CausedBy = EventEntryConverter.SerializeCausedBy(causedByChain);
            eventEntry.Content = redactionContent;
            eventEntry.ContentHashes = string.Empty;
            eventEntry.RevisedGeneration = null;
            eventEntry.OriginalContent = null;
            eventEntry.Revisions = null;

            scope.DbContext.Events.Update(eventEntry);
        }

        await scope.DbContext.SaveChangesAsync();
        return affectedEventTypes;
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetHeadSequenceNumber(IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var query = scope.DbContext.Events.AsQueryable();
        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        if (eventSourceId?.IsSpecified == true)
        {
            query = query.WhereEventSource(scope.DbContext, eventSourceId);
        }

        var firstEvent = await query
            .OrderBy(e => e.SequenceNumber)
            .FirstOrDefaultAsync();

        return firstEvent?.SequenceNumber is null
            ? EventSequenceNumber.Unavailable
            : new EventSequenceNumber(firstEvent.SequenceNumber);
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetTailSequenceNumber(
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = null,
        EventStreamId? eventStreamId = null,
        EventStreamType? eventStreamType = null)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var query = scope.DbContext.Events.AsQueryable();

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        if (eventSourceId?.IsSpecified == true)
        {
            query = query.WhereEventSource(scope.DbContext, eventSourceId);
        }

        if (eventSourceType?.IsDefaultOrUnspecified == false)
        {
            query = query.WhereSourceType(scope.DbContext, eventSourceType);
        }

        if (eventStreamId?.IsDefault == false)
        {
            query = query.WhereStreamId(scope.DbContext, eventStreamId);
        }

        if (eventStreamType?.IsAll == false)
        {
            query = query.WhereStreamType(scope.DbContext, eventStreamType);
        }

        var lastSequenceNumber = await query
            .OrderByDescending(e => e.SequenceNumber)
            .Select(e => (ulong?)e.SequenceNumber)
            .FirstOrDefaultAsync();

        return lastSequenceNumber is null
            ? EventSequenceNumber.Unavailable
            : new EventSequenceNumber(lastSequenceNumber.Value);
    }

    /// <inheritdoc/>
    public async Task<TailEventSequenceNumbers> GetTailSequenceNumbers(IEnumerable<EventType> eventTypes)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        // Get the overall tail (lowest sequence number in the sequence)
        var overallTail = await scope.DbContext.Events
            .MaxAsync(e => (ulong?)e.SequenceNumber);

        var overallTailSequenceNumber = overallTail.HasValue
            ? new EventSequenceNumber(overallTail.Value)
            : EventSequenceNumber.Unavailable;

        // Get the tail for the specified event types
        var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
        var tailForEventTypes = await scope.DbContext.Events
            .WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds)
            .MaxAsync(e => (ulong?)e.SequenceNumber);

        var tailForEventTypesSequenceNumber = tailForEventTypes.HasValue
            ? new EventSequenceNumber(tailForEventTypes.Value)
            : EventSequenceNumber.Unavailable;

        return new TailEventSequenceNumbers(
            eventSequenceId,
            eventTypes.ToImmutableList(),
            overallTailSequenceNumber,
            tailForEventTypesSequenceNumber);
    }

    /// <inheritdoc/>
    public async Task<IImmutableDictionary<EventType, EventSequenceNumber>> GetTailSequenceNumbersForEventTypes(IEnumerable<EventType> eventTypes)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var eventTypeList = eventTypes.ToList();
        var eventTypeIds = eventTypeList.ConvertAll(et => et.Id);
        var events = scope.DbContext.Events.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        var tailSequenceNumbers = await events.GroupByExactEventType(scope.DbContext)
            .Select(g => new { EventTypeId = g.Key.Id, MaxSequenceNumber = g.Max(e => e.SequenceNumber) })
            .ToListAsync();

        var result = new Dictionary<EventType, EventSequenceNumber>();

        foreach (var eventType in eventTypeList)
        {
            var tailEntry = tailSequenceNumbers.FirstOrDefault(t => t.EventTypeId == eventType.Id);
            result[eventType] = tailEntry is not null
                ? new EventSequenceNumber(tailEntry.MaxSequenceNumber)
                : EventSequenceNumber.Unavailable;
        }

        return result.ToImmutableDictionary();
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetNextSequenceNumberGreaterOrEqualThan(EventSequenceNumber sequenceNumber, IEnumerable<EventType>? eventTypes = null, EventSourceId? eventSourceId = null)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var nextSeqNumValue = sequenceNumber.Value;
        var query = scope.DbContext.Events.Where(e => e.SequenceNumber >= nextSeqNumValue);

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        if (eventSourceId?.IsSpecified == true)
        {
            query = query.WhereEventSource(scope.DbContext, eventSourceId);
        }

        var nextEvent = await query
            .OrderBy(e => e.SequenceNumber)
            .FirstOrDefaultAsync();

        return nextEvent?.SequenceNumber is null
            ? EventSequenceNumber.Unavailable
            : new EventSequenceNumber(nextEvent.SequenceNumber);
    }

    /// <inheritdoc/>
    public async Task<bool> HasEventsFor(EventSourceId eventSourceId)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        return await scope.DbContext.Events.WhereEventSource(scope.DbContext, eventSourceId).AnyAsync();
    }

    /// <inheritdoc/>
    public async Task<Catch<Option<AppendedEvent>>> TryGetLastEventBefore(EventTypeId eventTypeId, EventSourceId eventSourceId, EventSequenceNumber currentSequenceNumber)
    {
        try
        {
            await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

            var currentSequenceNumberValue = currentSequenceNumber.Value;
            var eventEntry = await scope.DbContext.Events
                .WhereEventSource(scope.DbContext, eventSourceId)
                .WhereExact(scope.DbContext, e => e.Type, eventTypeId)
                .Where(e => e.SequenceNumber < currentSequenceNumberValue)
                .OrderByDescending(e => e.SequenceNumber)
                .WithoutHistory()
                .FirstOrDefaultAsync();

            if (eventEntry is null)
            {
                return Option<AppendedEvent>.None();
            }

            var appendedEvent = await ToAppendedEvent(eventEntry, scope);
            return (Option<AppendedEvent>)appendedEvent;
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StoredEventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default)
    {
        var numbers = sequenceNumbers.Select(_ => _.Value).Distinct().ToArray();
        if (numbers.Length == 0)
        {
            return [];
        }
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);
        var entries = await scope.DbContext.Events.AsNoTracking()
            .Where(_ => numbers.Contains(_.SequenceNumber))
            .OrderBy(_ => _.SequenceNumber)
            .Select(_ => new EventEntry
            {
                SequenceNumber = _.SequenceNumber,
                Type = _.Type,
                EventSourceType = _.EventSourceType,
                EventSourceId = _.EventSourceId,
                EventStreamType = _.EventStreamType,
                EventStreamId = _.EventStreamId,
                Occurred = _.Occurred,
                CorrelationId = _.CorrelationId,
                Causation = _.Causation,
                CausedBy = _.CausedBy,
                Tags = _.Tags,
                Subject = _.Subject,
                EventSource = _.EventSource
            }).ToListAsync(cancellationToken);
        return entries.Select(_ => new StoredEventMetadata(
            _.SequenceNumber,
            _.Type,
            _.EventSourceType,
            _.EventSourceId,
            _.EventStreamType,
            _.EventStreamId,
            _.Occurred,
            new CorrelationId(Guid.Parse(_.CorrelationId)),
            EventEntryConverter.GetCausation(_),
            EventEntryConverter.GetCausedBy(_),
            EventEntryConverter.GetTags(_),
            new Subject(_.Subject ?? _.EventSourceId.Value),
            new EventSourceName(_.EventSource ?? string.Empty))).ToArray();
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> GetEventAt(EventSequenceNumber sequenceNumber)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var seqNumAt = sequenceNumber.Value;
        var eventEntry = await scope.DbContext.Events
            .FirstOrDefaultAsync(e => e.SequenceNumber == seqNumAt)
            ?? throw new InvalidOperationException($"Event with sequence number {sequenceNumber} not found in event sequence {eventSequenceId}");

        return await ToAppendedEvent(eventEntry, scope);
    }

    /// <inheritdoc/>
    public async Task<Option<AppendedEvent>> TryGetLastInstanceOfAny(EventSourceId eventSourceId, IEnumerable<EventTypeId> eventTypes)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var eventTypeIds = eventTypes.ToList();

        var eventEntry = await scope.DbContext.Events
            .WhereEventSource(scope.DbContext, eventSourceId)
            .WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds)
            .OrderByDescending(e => e.SequenceNumber)
            .WithoutHistory()
            .FirstOrDefaultAsync();

        if (eventEntry is null)
        {
            return Option<AppendedEvent>.None();
        }

        return await ToAppendedEvent(eventEntry, scope);
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        ReadFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, false, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetFromSequenceNumberWithHistory(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        ReadFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, true, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        GetRange(start, end, eventSourceId, eventTypes, tags, null, null, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetRangeWithHistory(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Tag>? tags = default, CancellationToken cancellationToken = default) =>
        ReadRange(start, end, eventSourceId, eventTypes, tags, null, null, true, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId, IEnumerable<EventType>? eventTypes, IEnumerable<Tag>? tags, EventSourceType? eventSourceType, EventStreamType? eventStreamType, CancellationToken cancellationToken) =>
        ReadRange(start, end, eventSourceId, eventTypes, tags, eventSourceType, eventStreamType, false, cancellationToken);

    /// <inheritdoc/>
    public async Task<IEventCursor> GetEventsWithLimit(
        EventSequenceNumber start,
        int limit,
        EventSourceId? eventSourceId = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = default,
        IEnumerable<Tag>? tags = default,
        CancellationToken cancellationToken = default)
    {
        var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var limitStartValue = start.Value;
        var query = scope.DbContext.Events.Where(e => e.SequenceNumber >= limitStartValue);

        if (eventSourceId?.IsSpecified == true)
        {
            query = query.WhereEventSource(scope.DbContext, eventSourceId);
        }

        if (eventStreamType?.IsAll == false)
        {
            query = query.WhereStreamType(scope.DbContext, eventStreamType);
        }

        if (eventStreamId?.IsDefault == false)
        {
            query = query.WhereStreamId(scope.DbContext, eventStreamId);
        }

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        query = ApplyTagsFilter(query, tags);

        query = query.OrderBy(e => e.SequenceNumber);
        query = query.Take(limit);

        return CreateCursor(query, scope, false, nameof(GetEventsWithLimit), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<EventCount> GetCountMatching(EventSequenceQueryCriteria criteria)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        return await ApplyCriteria(scope.DbContext, eventSequenceId.Value, criteria).CountAsync();
    }

    /// <inheritdoc/>
    public async Task<IEventCursor> GetPage(
        EventSequenceQueryCriteria criteria,
        int skip,
        int take,
        EventSequenceQuerySort? sort = null,
        CancellationToken cancellationToken = default)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var order = sort ?? EventSequenceQuerySort.Default;
        var query = ApplyCriteria(scope.DbContext, eventSequenceId.Value, criteria);
        var ordered = order.By switch
        {
            EventSequenceQuerySortBy.Occurred when scope.DbContext.Database.IsSqlite() => order.Descending ? query.OrderByDescending(e => SqliteOccurred.JulianDay(e.Occurred)) : query.OrderBy(e => SqliteOccurred.JulianDay(e.Occurred)),
            EventSequenceQuerySortBy.Occurred => order.Descending ? query.OrderByDescending(e => e.Occurred) : query.OrderBy(e => e.Occurred),
            EventSequenceQuerySortBy.EventType => order.Descending ? query.OrderByDescending(e => e.Type) : query.OrderBy(e => e.Type),
            EventSequenceQuerySortBy.EventSourceId => order.Descending ? query.OrderByDescending(e => e.EventSourceId) : query.OrderBy(e => e.EventSourceId),
            _ => order.Descending ? query.OrderByDescending(e => e.SequenceNumber) : query.OrderBy(e => e.SequenceNumber)
        };

        var entries = await ordered.Skip(skip).Take(take).ToListAsync(cancellationToken);

        // The page is bounded and its order is already decided here, so materialize it rather than
        // handing it to EventCursor - that cursor re-sorts ascending as it batches.
        var namedTags = await NamedTagEntries.LoadFor(scope.DbContext, eventSequenceId.Value, entries.Select(entry => entry.SequenceNumber), cancellationToken);
        var events = new List<AppendedEvent>(entries.Count);
        var schemas = new EventSchemaResolver(eventTypesStorage);
        foreach (var entry in entries)
        {
            events.Add(await EventEntryConverter.ToAppendedEvent(entry, eventStore, @namespace, identityStorage, NamedTagEntries.At(namedTags, entry.SequenceNumber), schemas.GetFor, converter));
        }

        return new MaterializedEventCursor(events)
        {
            ReadBatchMetrics = EventReadBatchMetrics.Kernel,
            ReadOperation = nameof(GetPage),
            StorageKind = EventReadBatchMetrics.Sql
        };
    }

    /// <inheritdoc/>
    public async Task<IEventCursor> GetWindow(
        EventSequenceNumber from,
        EventSequenceNumber until,
        int limit,
        bool descending,
        EventSourceId? eventSourceId = default,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = default,
        IEnumerable<Tag>? tags = default,
        CancellationToken cancellationToken = default)
    {
        if (limit < 1)
        {
            throw new InvalidEventSequenceWindowLimit(limit);
        }

        if (from.Value > long.MaxValue || from > until)
        {
            return new MaterializedEventCursor([]);
        }

        var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);
        var criteria = new EventSequenceQueryCriteria(
            eventSourceId,
            eventSourceType?.IsDefaultOrUnspecified == false ? eventSourceType : null,
            eventStreamType,
            EventTypes: eventTypes,
            Tags: tags);
        var first = from.Value;
        var last = Math.Min(until.Value, long.MaxValue);
        var query = ApplyCriteria(scope.DbContext, eventSequenceId.Value, criteria)
            .Where(e => e.SequenceNumber >= first && e.SequenceNumber <= last);
        if (eventStreamId is { Value.Length: > 0, IsDefault: false })
        {
            var streamId = eventStreamId.Value;
            query = query.WhereStreamId(scope.DbContext, streamId);
        }

        query = descending ? query.OrderByDescending(e => e.SequenceNumber) : query.OrderBy(e => e.SequenceNumber);
        var schemas = new EventSchemaResolver(eventTypesStorage);
        return new EventWindowCursor(
            query.Take(limit),
            scope,
            (entry, namedTags) => EventEntryConverter.ToAppendedEvent(entry, eventStore, @namespace, identityStorage, namedTags, schemas.GetFor, converter),
            cancellationToken)
        {
            ReadBatchMetrics = EventReadBatchMetrics.Kernel,
            ReadOperation = nameof(GetWindow)
        };
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<HistogramBucket>> GetHistogram(
        HistogramResolution resolution,
        EventSequenceQueryCriteria criteria,
        TimeSpan? maximumDuration = null,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);
        cancellationToken.ThrowIfCancellationRequested();

        return await OccurredHistogram.Count(scope.DbContext, ApplyCriteria(scope.DbContext, eventSequenceId.Value, criteria), resolution, cancellationToken);
    }

    /// <summary>
    /// Narrow a query to the events matching a set of criteria.
    /// </summary>
    /// <param name="context">The event sequence table context.</param>
    /// <param name="sequenceId">The current event sequence table name.</param>
    /// <param name="criteria">The <see cref="EventSequenceQueryCriteria"/> to apply.</param>
    /// <returns>The narrowed query - unchanged when the criteria narrows nothing.</returns>
    static IQueryable<EventEntry> ApplyCriteria(EventSequenceDbContext context, string sequenceId, EventSequenceQueryCriteria criteria)
    {
        var query = NamedTagFilters.Apply(context.Events, context.NamedTags, sequenceId, criteria.NamedTags);

        if (criteria.HasEventSourceId)
        {
            var eventSourceId = criteria.EventSourceId!.Value;
            query = query.WhereEventSource(context, eventSourceId);
        }

        if (criteria.HasEventSourceType)
        {
            var eventSourceType = criteria.EventSourceType!.Value;
            query = query.WhereSourceType(context, eventSourceType);
        }

        if (criteria.HasEventStreamType)
        {
            var eventStreamType = criteria.EventStreamType!.Value;
            query = query.WhereStreamType(context, eventStreamType);
        }

        if (criteria.HasCorrelationId)
        {
            // Stored the same way the writer serializes it, so the comparison stays a plain string match.
            var correlationId = criteria.CorrelationId!.ToString();
            query = query.WhereCorrelation(context, correlationId);
        }

        if (criteria.HasEventTypes)
        {
            var eventTypeIds = criteria.EventTypes!.Select(_ => _.Id).ToList();
            query = query.WhereExactEventTypes(context, e => e.Type, eventTypeIds);
        }

        query = ApplyOccurredWindow(context, query, criteria);

        return ApplyTagsFilter(query, criteria.Tags);
    }

    static IQueryable<EventEntry> ApplyOccurredWindow(EventSequenceDbContext context, IQueryable<EventEntry> query, EventSequenceQueryCriteria criteria)
    {
        var sqlite = context.Database.IsSqlite();
        if (criteria.OccurredFrom is not null)
        {
            var from = criteria.OccurredFrom.Value;
            var fromJulianDay = SqliteOccurred.JulianDay(from);
            query = sqlite ? query.Where(e => SqliteOccurred.JulianDay(e.Occurred) >= fromJulianDay) : query.Where(e => e.Occurred >= from);
        }

        if (criteria.OccurredTo is not null)
        {
            var to = criteria.OccurredTo.Value;
            var toJulianDay = SqliteOccurred.JulianDay(to);
            query = sqlite ? query.Where(e => SqliteOccurred.JulianDay(e.Occurred) < toJulianDay) : query.Where(e => e.Occurred < to);
        }

        return query;
    }

    /// <summary>
    /// Narrow a query to events carrying any of the given tags. Tags are stored as a JSON string array,
    /// so the filter matches on the exact serialized token of each tag (including quotes), which
    /// translates to provider-native string containment without needing JSON functions.
    /// </summary>
    /// <param name="query">The query to narrow.</param>
    /// <param name="tags">The tags to narrow to - null or empty means no narrowing.</param>
    /// <returns>The narrowed query.</returns>
    static IQueryable<EventEntry> ApplyTagsFilter(IQueryable<EventEntry> query, IEnumerable<Tag>? tags)
    {
        var tokens = tags?.Select(EventEntryConverter.SerializeTagToken).ToArray() ?? [];
        if (tokens.Length == 0)
        {
            return query;
        }

        var parameter = Expression.Parameter(typeof(EventEntry), "e");
        var tagsProperty = Expression.Property(parameter, nameof(EventEntry.Tags));
        var containsMethod = typeof(string).GetMethod(nameof(string.Contains), [typeof(string)])!;
        var body = tokens
            .Select(token => (Expression)Expression.Call(tagsProperty, containsMethod, Expression.Constant(token)))
            .Aggregate(Expression.OrElse);

        return query.Where(Expression.Lambda<Func<EventEntry, bool>>(body, parameter));
    }

    /// <summary>
    /// Resolves the next-available sequence number for the duplicate-append recovery path.
    /// </summary>
    /// <param name="scope">The <see cref="DbContextScope{EventSequenceDbContext}"/> for the event sequence table.</param>
    /// <returns>The next FREE <see cref="EventSequenceNumber"/> the append grain should jump to.</returns>
    /// <remarks>
    /// The <see cref="DuplicateEventSequenceNumber"/> contract is that this value is the next FREE
    /// slot the append grain jumps to (<c language="csharp">State.SequenceNumber = nextAvailable</c>) before it
    /// retries. Returning the occupied number that was just attempted would make the grain retry the
    /// same number, whose pre-read finds the same existing row again, returning the same number
    /// forever — an infinite livelock that permanently stalls the event sequence when the grain's
    /// persisted <c language="csharp">State.SequenceNumber</c> lags the real tail (silo restart, reset grain state, or
    /// a replayed append). Mirror the MongoDB and in-memory backends: the true next-available is the
    /// current stored tail plus one. A duplicate guarantees at least one row exists, but the empty
    /// case is guarded anyway.
    /// </remarks>
    static async Task<EventSequenceNumber> GetNextAvailableSequenceNumber(DbContextScope<EventSequenceDbContext> scope)
    {
        var highestSequenceNumber = await scope.DbContext.Events.MaxAsync(e => (ulong?)e.SequenceNumber);
        return highestSequenceNumber.HasValue
            ? new EventSequenceNumber(highestSequenceNumber.Value).Next()
            : EventSequenceNumber.First;
    }

    static bool ClearLeftoverHistory(EventEntry eventEntry)
    {
        if (eventEntry.OriginalContent is null && eventEntry.Revisions is null && string.IsNullOrEmpty(eventEntry.ContentHashes))
        {
            return false;
        }

        eventEntry.OriginalContent = null;
        eventEntry.Revisions = null;
        eventEntry.ContentHashes = string.Empty;
        return true;
    }

    async Task<bool> HasEventAt(EventSequenceNumber sequenceNumber)
    {
        await using var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);
        return await scope.DbContext.Events.AnyAsync(row => row.SequenceNumber == sequenceNumber.Value);
    }

    async Task<IEventCursor> ReadFromSequenceNumber(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId, EventSourceType? eventSourceType, EventStreamType? eventStreamType, EventStreamId? eventStreamId, IEnumerable<EventType>? eventTypes, IEnumerable<Tag>? tags, bool includeHistory, CancellationToken cancellationToken)
    {
        var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var query = scope.DbContext.Events.AsQueryable();

        if (eventSourceId?.IsSpecified == true)
        {
            query = query.WhereEventSource(scope.DbContext, eventSourceId);
        }

        if (eventSourceType?.IsDefaultOrUnspecified == false)
        {
            var resolvedEventSourceType = eventSourceType.Value;
            query = query.WhereSourceType(scope.DbContext, resolvedEventSourceType);
        }

        if (eventStreamType?.IsAll == false)
        {
            query = query.WhereStreamType(scope.DbContext, eventStreamType);
        }

        if (eventStreamId?.IsDefault == false)
        {
            query = query.WhereStreamId(scope.DbContext, eventStreamId);
        }

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        query = ApplyTagsFilter(query, tags);

        return CreateCursor(query, scope, includeHistory, includeHistory ? nameof(GetFromSequenceNumberWithHistory) : nameof(GetFromSequenceNumber), cancellationToken, sequenceNumber);
    }

    async Task<IEventCursor> ReadRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId, IEnumerable<EventType>? eventTypes, IEnumerable<Tag>? tags, EventSourceType? eventSourceType, EventStreamType? eventStreamType, bool includeHistory, CancellationToken cancellationToken)
    {
        var scope = await database.EventSequenceTable(eventStore, @namespace, eventSequenceId);

        var query = scope.DbContext.Events.AsQueryable();

        // EventSequenceNumber.Max (ulong.MaxValue - 1) means "no upper bound". The SQL column
        // is BIGINT (signed int64) so the ulong value wraps to -2 when EF binds the parameter,
        // and the original Where clause matched zero rows. Skip the upper-bound predicate
        // entirely when the caller signals "unbounded" by passing Max.
        if (end != EventSequenceNumber.Max)
        {
            var endValue = end.Value;
            query = query.Where(e => e.SequenceNumber <= endValue);
        }

        if (eventSourceId?.IsSpecified == true)
        {
            query = query.WhereEventSource(scope.DbContext, eventSourceId);
        }

        if (eventSourceType?.IsDefaultOrUnspecified == false)
        {
            var resolvedEventSourceType = eventSourceType.Value;
            query = query.WhereSourceType(scope.DbContext, resolvedEventSourceType);
        }

        if (eventStreamType?.IsAll == false)
        {
            query = query.WhereStreamType(scope.DbContext, eventStreamType);
        }

        if (eventTypes?.Any() == true)
        {
            var eventTypeIds = eventTypes.Select(et => et.Id).ToList();
            query = query.WhereExactEventTypes(scope.DbContext, e => e.Type, eventTypeIds);
        }

        query = ApplyTagsFilter(query, tags);

        return CreateCursor(query, scope, includeHistory, includeHistory ? nameof(GetRangeWithHistory) : nameof(GetRange), cancellationToken, start);
    }

    EventCursor CreateCursor(IQueryable<EventEntry> query, DbContextScope<EventSequenceDbContext> scope, bool includeHistory, string operation, CancellationToken cancellationToken, EventSequenceNumber? start = null)
    {
        var schemas = new EventSchemaResolver(eventTypesStorage);
        return new(query, scope, eventStore, @namespace, identityStorage, start, 100, cancellationToken)
        {
            ReadBatchMetrics = EventReadBatchMetrics.Kernel,
            ReadOperation = operation,
            IncludeHistory = includeHistory,
            ConvertEntry = (entry, tags) => EventEntryConverter.ToAppendedEvent(entry, eventStore, @namespace, identityStorage, tags, schemas.GetFor, converter)
        };
    }

    async Task<AppendedEvent> ToAppendedEvent(EventEntry entry, DbContextScope<EventSequenceDbContext> scope)
    {
        if (entry.Type != GlobalEventTypes.Redaction && entry.Revisions is not null && !RevisionHistory.IsCurrent(entry))
        {
            logger.IncompleteRevisionHistory(entry.SequenceNumber);
        }
        var namedTags = await NamedTagEntries.LoadFor(scope.DbContext, eventSequenceId.Value, [entry.SequenceNumber]);
        var schemas = new EventSchemaResolver(eventTypesStorage);
        return await EventEntryConverter.ToAppendedEvent(entry, eventStore, @namespace, identityStorage, NamedTagEntries.At(namedTags, entry.SequenceNumber), schemas.GetFor, converter);
    }

    async Task<AppendedEvent> BuildAppendedEventFromRedactionEntry(EventEntry redactionEntry, DbContextScope<EventSequenceDbContext> scope)
    {
        var redactionEventType = EventEntryConverter.GetEventType(redactionEntry);
        var content = EventEntryConverter.GetContentForGeneration(redactionEntry, redactionEventType.Generation);
        var eventCausation = EventEntryConverter.GetCausation(redactionEntry);
        var eventCausedBy = EventEntryConverter.GetCausedBy(redactionEntry);

        var eventMetadata = new EventContext(
            redactionEventType,
            redactionEntry.EventSourceType,
            redactionEntry.EventSourceId,
            redactionEntry.EventStreamType,
            redactionEntry.EventStreamId,
            new EventSequenceNumber(redactionEntry.SequenceNumber),
            redactionEntry.Occurred,
            eventStore,
            @namespace,
            new CorrelationId(Guid.Parse(redactionEntry.CorrelationId)),
            eventCausation,
            await identityStorage.GetFor(eventCausedBy),
            [],
            EventEntryConverter.GetHashForGeneration(redactionEntry, redactionEventType.Generation),
            Subject: EventEntryConverter.GetSubject(redactionEntry))
        {
            NamedTags = NamedTagEntries.At(await NamedTagEntries.LoadFor(scope.DbContext, eventSequenceId.Value, [redactionEntry.SequenceNumber]), redactionEntry.SequenceNumber)
        };

        return new AppendedEvent(eventMetadata, content);
    }
}
