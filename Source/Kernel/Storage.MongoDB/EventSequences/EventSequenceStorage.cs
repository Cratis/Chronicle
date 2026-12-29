// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Monads;
using Cratis.Strings;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences;

#pragma warning disable CA1849, MA0042 // MongoDB breaks the Orleans task model internally, so it won't return to the task scheduler

/// <summary>
/// Represents an implementation of <see cref="IEventSequenceStorage"/> for MongoDB.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="EventSequenceStorage"/> class.
/// </remarks>
/// <param name="eventStore"><see cref="EventStoreName"/> the storage is for.</param>
/// <param name="namespace"><see cref="EventStoreNamespaceName"/> the storage is for.</param>
/// <param name="eventSequenceId">The <see cref="EventSequenceId"/> the storage represent.</param>
/// <param name="database">Provider for <see cref="IEventStoreNamespaceDatabase"/> to use.</param>
/// <param name="converter"><see cref="IEventConverter"/> to convert event types.</param>
/// <param name="eventTypesStorage">The <see cref="IEventTypesStorage"/> for working with the schema types.</param>
/// <param name="identityStorage"><see cref="IIdentityStorage"/>.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between expando object and json objects.</param>
/// <param name="jsonSerializerOptions">The global <see cref="JsonSerializerOptions"/>.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
/// <param name="scheduledAppends">The namespace's scheduled appends, which an append can commit with its events.</param>
public partial class EventSequenceStorage(
    EventStoreName eventStore,
    EventStoreNamespaceName @namespace,
    EventSequenceId eventSequenceId,
    IEventStoreNamespaceDatabase database,
    IEventConverter converter,
    IEventTypesStorage eventTypesStorage,
    IIdentityStorage identityStorage,
    Json.IExpandoObjectConverter expandoObjectConverter,
    JsonSerializerOptions jsonSerializerOptions,
    ILogger<EventSequenceStorage> logger,
    ScheduledAppends.ScheduledAppendsStorage? scheduledAppends = null) : IEventSequenceStorage, IEventPublicationStorage, IAppendWithSchedulesStorage
{
    /// <summary>
    /// The number of events the driver fetches from the server per round trip when a cursor is read. Left to the
    /// driver, a batch is whatever fits in 16 MB - tens of thousands of events that are all materialized
    /// at once, several times over, long before the observer reading them has got through the first hundred.
    /// </summary>
    const int CursorBatchSize = 1000;

    static readonly FindOptions _cursorFindOptions = new() { BatchSize = CursorBatchSize };

    readonly IMongoCollection<Event> _collection = database.GetEventSequenceCollectionFor(eventSequenceId);

    /// <inheritdoc/>
    public bool SupportsRevisionTracking => true;

    /// <summary>
    /// Gets the effect receipt indexes.
    /// </summary>
    internal static IReadOnlyList<CreateIndexModel<BsonDocument>> EffectReceiptIndexes { get; } =
    [
        new(Builders<BsonDocument>.IndexKeys.Ascending("occurrenceId"), new CreateIndexOptions { Name = "occurrenceId" })
    ];

    /// <summary>
    /// Gets the additional event sequence indexes.
    /// </summary>
    internal static IReadOnlyList<CreateIndexModel<Event>> SequenceIndexes { get; } =
    [
        new(Builders<Event>.IndexKeys.Ascending(e => e.PublicationId), new CreateIndexOptions { Unique = true, Sparse = true, Name = "publication_identity" })
    ];

    /// <summary>
    /// Gets the source of the <see cref="Stopwatch"/> timestamps that measure how long a batch has been retried.
    /// </summary>
    internal Func<long> BatchRetryTimestamp { get; init; } = Stopwatch.GetTimestamp;

    /// <summary>
    /// Gets the estimated stored-content byte budget for each converted cursor batch.
    /// </summary>
    internal long MaxBytesPerReadBatch { get; init; }

    /// <inheritdoc/>
    public string SerializeContentForVerification(ExpandoObject content, JsonSchema schema) => EventContentBson.ToJson(SerializeContent(content, schema));

    /// <inheritdoc/>
    public async Task<Chronicle.Storage.EventSequences.EventSequenceState> GetState()
    {
        var collection = database.GetCollection<EventSequenceState>(WellKnownCollectionNames.EventSequences);
        var filter = Builders<EventSequenceState>.Filter.Eq(new StringFieldDefinition<EventSequenceState, string>("_id"), eventSequenceId);
        using var cursor = await collection.FindAsync(filter).ConfigureAwait(false);
        var state = await cursor.FirstOrDefaultAsync();
        return state?.ToChronicle() ?? new Chronicle.Storage.EventSequences.EventSequenceState();
    }

    /// <inheritdoc/>
    public Task SaveState(Chronicle.Storage.EventSequences.EventSequenceState state) => SaveState(state, null, CancellationToken.None);

    /// <inheritdoc/>
    public async Task<EventCount> GetCount(
        EventSequenceNumber? lastEventSequenceNumber = null,
        IEnumerable<EventType>? eventTypes = null,
        IEnumerable<Concepts.Events.Tag>? tags = null)
    {
        var filters = new List<FilterDefinition<Event>>();
        if (lastEventSequenceNumber is not null)
        {
            filters.Add(Builders<Event>.Filter.Lte(_ => _.SequenceNumber, lastEventSequenceNumber));
        }
        if (eventTypes?.Any() ?? false)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }
        if (tags?.Any() ?? false)
        {
            filters.Add(Builders<Event>.Filter.AnyIn(e => e.Tags, tags.Select(_ => _.Value).ToArray()));
        }
        if (filters.Count == 0)
        {
            filters.Add(FilterDefinition<Event>.Empty);
        }

        var filter = Builders<Event>.Filter.And([.. filters]);
        var collection = _collection;
        return await collection.CountDocumentsAsync(filter).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<EventCount> GetCountMatching(EventSequenceQueryCriteria criteria)
    {
        var collection = _collection;
        return await collection.CountDocumentsAsync(CreateFilterFor(criteria)).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task<IEventCursor> GetPage(
        EventSequenceQueryCriteria criteria,
        int skip,
        int take,
        EventSequenceQuerySort? sort = null,
        CancellationToken cancellationToken = default)
    {
        // MongoDB treats a limit of zero as no limit, so asking for no events has to be answered here.
        if (take < 1)
        {
            return new MaterializedEventCursor([]);
        }

        var order = sort ?? EventSequenceQuerySort.Default;
        var collection = _collection;
        var find = collection.Find(CreateFilterFor(criteria), _cursorFindOptions);
        var sorted = order.By switch
        {
            EventSequenceQuerySortBy.Occurred => order.Descending ? find.SortByDescending(_ => _.Occurred) : find.SortBy(_ => _.Occurred),
            EventSequenceQuerySortBy.EventType => order.Descending ? find.SortByDescending(_ => _.Type) : find.SortBy(_ => _.Type),
            EventSequenceQuerySortBy.EventSourceId => order.Descending ? find.SortByDescending(_ => _.EventSourceId) : find.SortBy(_ => _.EventSourceId),
            _ => order.Descending ? find.SortByDescending(_ => _.SequenceNumber) : find.SortBy(_ => _.SequenceNumber)
        };

        var cursor = await sorted
            .Skip(skip)
            .Limit(take)
            .ToCursorAsync(cancellationToken)
            .ConfigureAwait(false);

        return CreateEventCursor(cursor, nameof(GetPage), cancellationToken);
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
        IEnumerable<Concepts.Events.Tag>? tags = default,
        CancellationToken cancellationToken = default)
    {
        if (limit < 1)
        {
            throw new InvalidEventSequenceWindowLimit(limit);
        }

        var criteria = new EventSequenceQueryCriteria(
            eventSourceId,
            eventSourceType?.IsDefaultOrUnspecified == false ? eventSourceType : null,
            eventStreamType,
            EventTypes: eventTypes,
            Tags: tags);
        if (from.Value > long.MaxValue || from > until)
        {
            return new MaterializedEventCursor([]);
        }

        var upper = (EventSequenceNumber)Math.Min(until.Value, long.MaxValue);
        var filter = CreateFilterFor(criteria) &
            Builders<Event>.Filter.Gte(_ => _.SequenceNumber, from) &
            Builders<Event>.Filter.Lte(_ => _.SequenceNumber, upper);
        if (eventStreamId is { Value.Length: > 0, IsDefault: false })
        {
            filter &= Builders<Event>.Filter.Eq(_ => _.EventStreamId, eventStreamId);
        }

        var find = _collection.Find(filter, _cursorFindOptions);
        var sorted = descending ? find.SortByDescending(_ => _.SequenceNumber) : find.SortBy(_ => _.SequenceNumber);
        var cursor = await sorted.Limit(limit).ToCursorAsync(cancellationToken).ConfigureAwait(false);
        return CreateEventCursor(cursor, nameof(GetWindow), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<HistogramBucket>> GetHistogram(
        HistogramResolution resolution,
        EventSequenceQueryCriteria criteria,
        TimeSpan? maximumDuration = null,
        CancellationToken cancellationToken = default)
    {
        var collection = _collection;
        var pipeline = PipelineDefinition<Event, BsonDocument>.Create(
            new BsonDocument("$match", CreateFilterFor(criteria).Render(new(collection.DocumentSerializer, collection.Settings.SerializerRegistry))),
            new BsonDocument("$group", CreateHistogramGroup(resolution)),
            new BsonDocument("$sort", new BsonDocument("_id", 1)));

        try
        {
            using var results = await collection.AggregateAsync(pipeline, new AggregateOptions { MaxTime = maximumDuration }, cancellationToken).ConfigureAwait(false);
            var buckets = await results.ToListAsync(cancellationToken).ConfigureAwait(false);

            return buckets
                .Select(_ => new HistogramBucket(
                    new DateTimeOffset(DateTime.SpecifyKind(_["_id"].ToUniversalTime(), DateTimeKind.Utc)),
                    _["count"].ToInt64()))
                .ToArray();
        }
        catch (MongoExecutionTimeoutException exception) when (maximumDuration is not null)
        {
            throw new TimeoutException("Histogram aggregation exceeded the storage execution time limit.", exception);
        }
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
        IEnumerable<Concepts.Events.Tag> tags,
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
        IEnumerable<Concepts.Events.Tag> tags,
        DateTimeOffset occurred,
        IDictionary<EventTypeGeneration, ExpandoObject> content,
        IDictionary<EventTypeGeneration, EventHash> contentHashes,
        Subject? subject,
        IReadOnlyCollection<NamedTag> namedTags)
    {
        var writeIssued = false;
        var writeAcknowledged = false;
        try
        {
            occurred = StoredTimestamps.Normalize(occurred);
            causation = causation.Select(StoredTimestamps.Normalize).ToArray();
            var generationalContent = new Dictionary<string, BsonDocument>();
            foreach (var (generation, expandoContent) in content)
            {
                var schema = await ResolveSchemaForSerialization(eventType.Id, generation);
                generationalContent[generation.ToString()] = SerializeContent(expandoContent, schema);
            }

            var hashesForStorage = contentHashes.ToDictionary(
                kvp => kvp.Key.ToString(),
                kvp => kvp.Value.Value);

            var @event = new Event(
                sequenceNumber,
                correlationId,
                causation,
                causedByChain,
                eventType.Id,
                occurred,
                eventSourceType,
                eventSourceId,
                eventStreamType,
                eventStreamId,
                tags.Select(_ => _.Value),
                generationalContent,
                hashesForStorage,
                [],
                subject?.IsSet == true ? subject : null)
            {
                AppendedGeneration = eventType.Generation.Value,
                NamedTags = namedTags.Select(tag => new NamedTagDocument(tag.Name.Value, tag.Value)).ToArray()
            };
            var collection = _collection;
            writeIssued = true;
            await collection.InsertOneAsync(@event).ConfigureAwait(false);
            writeAcknowledged = true;

            // Return the content for the event type's generation
            var returnContent = content.TryGetValue(eventType.Generation, out var value) ? value : content.Values.FirstOrDefault() ?? [];

            // Build generational content so real-time subscribers can pick the right generation
            var genContentDict = new Dictionary<int, string>();
            foreach (var (gen, genDoc) in generationalContent)
            {
                if (int.TryParse(gen, out var genNumber))
                    genContentDict[genNumber] = EventContentBson.ToJson(genDoc);
            }

            var eventHash = contentHashes.TryGetValue(eventType.Generation, out var hash) ? hash : EventHash.NotSet;

            var resolvedSubject = subject?.IsSet == true ? subject : new Subject(eventSourceId.Value);
            return Result<AppendedEvent, DuplicateEventSequenceNumber>.Success(new AppendedEvent(
                new(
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
                {
                    NamedTags = namedTags,
                    AppendedGeneration = eventType.Generation
                },
                returnContent)
            {
                GenerationalContent = genContentDict,
                GenerationalHashes = contentHashes.ToDictionary(_ => (int)_.Key.Value, _ => _.Value)
            });
        }
        catch (MongoWriteException error) when (writeIssued && !writeAcknowledged && SequenceNumberCollisions.IsSequenceNumberCollision(error))
        {
            // Get the highest sequence number in the collection and add 1 to get the next available
            var highest = await ReadTailSequenceNumber(FilterDefinition<Event>.Empty).ConfigureAwait(false);
            var nextAvailableSequenceNumber = highest?.Next() ?? EventSequenceNumber.First;
            return new DuplicateEventSequenceNumber(nextAvailableSequenceNumber);
        }
        catch (MongoWriteException error) when (writeIssued && !writeAcknowledged && SequenceNumberCollisions.IsDefinitiveDuplicateKey(error))
        {
            throw new EventsNotCommitted(error);
        }
        catch (Exception error) when (!writeAcknowledged)
        {
            throw ClassifySingleAppendFailure(error, writeIssued);
        }
    }

    /// <inheritdoc/>
    public Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendManyWithNamedTags(IEnumerable<EventToAppendToStorage> events) => AppendMany(events);

    /// <inheritdoc/>
    public async Task<Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>> AppendMany(IEnumerable<EventToAppendToStorage> events)
    {
        var result = await AppendBatch(events, false);
        return result.TryGetResult(out var appended) ? Result<IEnumerable<AppendedEvent>, DuplicateEventSequenceNumber>.Success(appended) : result.GetError().AsT0;
    }

    /// <inheritdoc/>
    public async Task<IEventCursor> ReadBackAppend(EventSequenceNumber first, EventSequenceNumber last, CancellationToken cancellationToken = default)
    {
        var collection = _collection.WithReadConcern(ReadConcern.Majority).WithReadPreference(ReadPreference.Primary);
        var filter = Builders<Event>.Filter.Gte(e => e.SequenceNumber, first) & Builders<Event>.Filter.Lte(e => e.SequenceNumber, last);
        var cursor = await collection.Find(filter, _cursorFindOptions).SortByAscendingSequenceNumber().ToCursorAsync(cancellationToken).ConfigureAwait(false);
        return CreateEventCursor(cursor, nameof(ReadBackAppend), cancellationToken);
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
        logger.Revising(eventSequenceId, sequenceNumber);
        var collection = _collection;

        var schema = await eventTypesStorage.GetFor(eventType.Id, eventType.Generation);
        var jsonObject = expandoObjectConverter.ToJsonObject(content, schema.Schema);
        var document = EventContentBson.FromJson(JsonSerializer.Serialize(jsonObject, jsonSerializerOptions), schema.Schema);

        var revision = new EventRevision(
            eventType.Generation,
            correlationId,
            causation,
            causedByChain.First(),
            occurred,
            new Dictionary<string, BsonDocument>
            {
                { eventType.Generation.ToString(), document }
            },
            new Dictionary<string, string>
            {
                { eventType.Generation.ToString(), hash.Value }
            });

        var filter = Builders<Event>.Filter.Eq(e => e.SequenceNumber, sequenceNumber) &
                     Builders<Event>.Filter.Eq(e => e.Type, eventType.Id);
        var update = Builders<Event>.Update.Push(e => e.Revisions, revision);

        var result = await collection.UpdateOneAsync(filter, update).ConfigureAwait(false);
        if (result.MatchedCount == 0)
        {
            logger.RevisionSkippedForChangedEvent(eventSequenceId, sequenceNumber);
        }
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> Redact(
        EventSequenceNumber sequenceNumber,
        RedactionReason reason,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        DateTimeOffset occurred)
    {
        logger.Redacting(eventSequenceId, sequenceNumber);
        var collection = _collection;

        // Read the original auditing fields for the marker. Only the writer that changes the type
        // to Redaction returns the original type, allowing the caller to skip duplicate rewinds.
        var unredactedFilter = Builders<Event>.Filter.And(
            Builders<Event>.Filter.Eq(_ => _.SequenceNumber, sequenceNumber),
            Builders<Event>.Filter.Ne(_ => _.Type, GlobalEventTypes.Redaction));

        var existingRaw = await collection.Find(unredactedFilter)
                                          .Limit(1)
                                          .SingleOrDefaultAsync()
                                          .ConfigureAwait(false);

        if (existingRaw is not null)
        {
            var updateModel = CreateRedactionUpdateModelFor(existingRaw, reason, correlationId, causation, causedByChain, occurred, jsonSerializerOptions);
            var updateResult = await collection.UpdateOneAsync(updateModel.Filter, updateModel.Update).ConfigureAwait(false);
            if (updateResult.ModifiedCount != 0)
            {
                return await converter.ToAppendedEvent(existingRaw);
            }
        }

        // Clean up revisions and original hashes left on older markers without replacing the marker.
        // This also handles another writer redacting after the original read.
        logger.RedactionAlreadyApplied(eventSequenceId, sequenceNumber);
        var cleanup = ClearRedactedHistory(sequenceNumber);
        var redactedRaw = await collection.FindOneAndUpdateAsync(
            cleanup.Filter,
            cleanup.Update,
            new FindOneAndUpdateOptions<Event> { ReturnDocument = ReturnDocument.After }).ConfigureAwait(false);
        redactedRaw ??= await collection.Find(Builders<Event>.Filter.Eq(_ => _.SequenceNumber, sequenceNumber))
                                        .Limit(1)
                                        .SingleAsync()
                                        .ConfigureAwait(false);
        return await converter.ToAppendedEvent(redactedRaw);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<EventType>> Redact(
        EventSourceId eventSourceId,
        RedactionReason reason,
        IEnumerable<EventType>? eventTypes,
        CorrelationId correlationId,
        IEnumerable<Causation> causation,
        IEnumerable<IdentityId> causedByChain,
        DateTimeOffset occurred)
    {
        logger.RedactingMultiple(eventSequenceId, eventSourceId, eventTypes ?? []);
        var collection = _collection;
        var affectedEventTypes = new HashSet<EventType>();

        // Build filter to iterate raw documents so we can preserve the original event context in replacement content
        var filters = new List<FilterDefinition<Event>>
        {
            Builders<Event>.Filter.Gte(_ => _.SequenceNumber, EventSequenceNumber.First),
            Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId)
        };

        if (eventTypes?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }

        var bulkFilter = Builders<Event>.Filter.And([.. filters]);
        using var cursor = await collection.Find(bulkFilter, _cursorFindOptions)
                                           .SortByAscendingSequenceNumber()
                                           .ToCursorAsync()
                                           .ConfigureAwait(false);

        while (await cursor.MoveNextAsync().ConfigureAwait(false))
        {
            var updates = new List<UpdateOneModel<Event>>();
            foreach (var rawEvent in cursor.Current)
            {
                if (rawEvent.Type == GlobalEventTypes.Redaction)
                {
                    logger.RedactionAlreadyApplied(eventSequenceId, rawEvent.SequenceNumber);
                    updates.Add(ClearRedactedHistory(rawEvent.SequenceNumber));
                    continue;
                }

                updates.Add(CreateRedactionUpdateModelFor(rawEvent, reason, correlationId, causation, causedByChain, occurred, jsonSerializerOptions));
                affectedEventTypes.Add(new EventType(rawEvent.Type, EventTypeGeneration.First, false));
            }

            if (updates.Count > 0)
            {
                await collection.BulkWriteAsync(updates).ConfigureAwait(false);
            }
        }

        return affectedEventTypes;
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetHeadSequenceNumber(
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null)
    {
        logger.GettingHeadSequenceNumber(eventSequenceId);

        var collection = _collection;
        var filters = new List<FilterDefinition<Event>>();
        if (eventTypes?.Any() ?? false)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }

        if (eventSourceId?.IsSpecified == true)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId));
        }

        var filter = Builders<Event>.Filter.And([.. filters]);

        var highest = await collection.Find(filter)
                                      .SortByAscendingSequenceNumber()
                                      .Limit(1)
                                      .SingleOrDefaultAsync()
                                      .ConfigureAwait(false);
        return highest?.SequenceNumber ?? EventSequenceNumber.Unavailable;
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetTailSequenceNumber(
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = null,
        EventStreamId? eventStreamId = null,
        EventStreamType? eventStreamType = null)
    {
        logger.GettingTailSequenceNumber(eventSequenceId);

        var filters = new List<FilterDefinition<Event>>();

        if (eventTypes?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }

        if (eventSourceId?.IsSpecified == true)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId));
        }

        if (eventSourceType?.IsDefaultOrUnspecified == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceType, eventSourceType));
        }

        if (eventStreamType?.IsAll == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamType, eventStreamType));
        }

        if (eventStreamId?.IsDefault == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamId, eventStreamId));
        }

        if (filters.Count == 0)
        {
            filters.Add(FilterDefinition<Event>.Empty);
        }

        var filter = Builders<Event>.Filter.And([.. filters]);
        return await ReadTailSequenceNumber(filter).ConfigureAwait(false) ?? EventSequenceNumber.Unavailable;
    }

    /// <inheritdoc/>
    public Task<TailEventSequenceNumbers> GetTailSequenceNumbers(
        IEnumerable<EventType> eventTypes)
    {
        var collection = database.GetEventSequenceCollectionAsBsonFor(eventSequenceId);
        var sort = PipelineStageDefinitionBuilder.Sort<BsonDocument>(/*lang=json*/ "{ '_id' : -1 }");
        var limit = PipelineStageDefinitionBuilder.Limit<BsonDocument>(1);
        var tailProjection = PipelineStageDefinitionBuilder.Project<BsonDocument>(/*lang=json*/ $"{{ '{nameof(TailEventSequenceNumbers.Tail)}': '$_id'}}");
        var tailPipeline = PipelineDefinition<BsonDocument, BsonDocument>.Create([sort, limit, tailProjection]);
        var tailFacet = AggregateFacet.Create("tail", tailPipeline);

        var filter = Builders<BsonDocument>.Filter.In(nameof(Event.Type).ToCamelCase(), eventTypes.Select(_ => _.Id));
        var tailForEventTypesMatch = PipelineStageDefinitionBuilder.Match(filter);
        var tailForEventTypesProjection = PipelineStageDefinitionBuilder.Project<BsonDocument>(/*lang=json*/ $"{{ '{nameof(TailEventSequenceNumbers.TailForEventTypes)}': '$_id'}}");
        var tailForEventTypesPipeline = PipelineDefinition<BsonDocument, BsonDocument>.Create([tailForEventTypesMatch, sort, limit, tailForEventTypesProjection]);
        var tailForEventTypesFacet = AggregateFacet.Create("tailForEventTypes", tailForEventTypesPipeline);

        var sequenceNumbers = collection
            .Aggregate()
            .Facet(tailFacet, tailForEventTypesFacet)
            .Project<BsonDocument>($"{{'{nameof(TailEventSequenceNumbers.Tail)}': {{ '$arrayElemAt': ['$tail.{nameof(TailEventSequenceNumbers.Tail)}',0] }}, '{nameof(TailEventSequenceNumbers.TailForEventTypes)}': {{ '$arrayElemAt': ['$tail2.{nameof(TailEventSequenceNumbers.TailForEventTypes)}',0] }} }}")
            .Single();

        var hasTail = !(!sequenceNumbers.TryGetValue("Tail", out var tail) || tail is null || tail is BsonNull);
        var hasTailForEventTypes = !(!sequenceNumbers.TryGetValue("TailForEventTypes", out var tailForEventTypes) || tailForEventTypes is null || tailForEventTypes is BsonNull);

        return Task.FromResult(new TailEventSequenceNumbers(
            eventSequenceId,
            eventTypes.ToImmutableList(),
            hasTail ? ToEventSequenceNumber(tail!) : EventSequenceNumber.Unavailable,
            hasTailForEventTypes ? ToEventSequenceNumber(tailForEventTypes!) : EventSequenceNumber.Unavailable));
    }

    /// <inheritdoc/>
    public async Task<IImmutableDictionary<EventType, EventSequenceNumber>> GetTailSequenceNumbersForEventTypes(IEnumerable<EventType> eventTypes)
    {
        var eventTypeIds = eventTypes.Select(_ => _.Id.Value).ToArray();
        logger.GettingTailSequenceNumbersForEventTypes(eventSequenceId, eventTypeIds);

        var collection = database.GetEventSequenceCollectionAsBsonFor(eventSequenceId);

        var eventTypesFilter = Builders<BsonDocument>.Filter.In(new StringFieldDefinition<BsonDocument, string>(nameof(Event.Type).ToCamelCase()), eventTypeIds);
        var sortDefinition = Builders<BsonDocument>.Sort.Descending("_id");
        var groupDefinitions = new BsonDocument
        {
            { "_id", "$type" },
            { "tail", new BsonDocument("$first", "$_id") }
        };

        var aggregation = collection.Aggregate()
                  .Match(eventTypesFilter)
                  .Sort(sortDefinition)
                  .Group(groupDefinitions);

        var result = await aggregation.ToListAsync().ConfigureAwait(false);
        var resultAsDictionary = eventTypes.ToDictionary(_ => _, _ => EventSequenceNumber.Unavailable);
        foreach (var item in result)
        {
            var eventType = eventTypes.FirstOrDefault(_ => _.Id == (EventTypeId)item["_id"].AsString);
            if (eventType != null)
            {
                resultAsDictionary[eventType] = ToEventSequenceNumber(item["tail"]);
            }
        }

        return resultAsDictionary.ToImmutableDictionary();
    }

    /// <inheritdoc/>
    public async Task<EventSequenceNumber> GetNextSequenceNumberGreaterOrEqualThan(
        EventSequenceNumber sequenceNumber,
        IEnumerable<EventType>? eventTypes = null,
        EventSourceId? eventSourceId = null)
    {
        var collection = database.GetEventSequenceCollectionFor(eventSequenceId);
        var filters = new List<FilterDefinition<Event>>
            {
                Builders<Event>.Filter.Gte(_ => _.SequenceNumber, sequenceNumber)
            };

        if (eventTypes?.Any() ?? false)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }
        if (eventSourceId?.IsSpecified == true)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId));
        }

        var filter = Builders<Event>.Filter.And([.. filters]);

        // Ascending: the next qualifying event at or after a position is the nearest one, which is what the
        // name promises and what the SQL and in-memory implementations answer with. Sorting the other way
        // answered with the last qualifying event instead, so a caller resuming from what it was told would
        // skip everything between where it asked and where the sequence happened to end.
        var next = await collection.Find(filter)
                                   .SortByAscendingSequenceNumber()
                                   .Limit(1)
                                   .FirstOrDefaultAsync()
                                   .ConfigureAwait(false);
        return next?.SequenceNumber ?? EventSequenceNumber.Unavailable;
    }

    /// <inheritdoc/>
    public async Task<bool> HasEventsFor(EventSourceId eventSourceId)
    {
        var filter = Builders<Event>.Filter.Eq(_ => _.EventSourceId, eventSourceId);
        var collection = _collection;
        var count = await collection.Find(filter)
                                    .CountDocumentsAsync()
                                    .ConfigureAwait(false);
        return count > 0;
    }

    /// <inheritdoc/>
    public async Task<Catch<Option<AppendedEvent>>> TryGetLastEventBefore(EventTypeId eventTypeId, EventSourceId eventSourceId, EventSequenceNumber currentSequenceNumber)
    {
        try
        {
            var filter = Builders<Event>.Filter.And(
                Builders<Event>.Filter.Eq(_ => _.Type, eventTypeId),
                Builders<Event>.Filter.Eq(_ => _.EventSourceId, eventSourceId),
                Builders<Event>.Filter.Lt(_ => _.SequenceNumber, currentSequenceNumber));

            var @event = await _collection.Find(filter)
                .SortByDescendingSequenceNumber()
                .Limit(1)
                .FirstOrDefaultAsync()
                .ConfigureAwait(false);

            return @event != null
                ? await converter.ToAppendedEvent(@event)
                : Option<AppendedEvent>.None();
        }
        catch (Exception ex)
        {
            return ex;
        }
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyList<StoredEventMetadata>> GetMetadataAt(IEnumerable<EventSequenceNumber> sequenceNumbers, CancellationToken cancellationToken = default)
    {
        var numbers = sequenceNumbers.Distinct().ToArray();
        if (numbers.Length == 0)
        {
            return [];
        }
        var filter = Builders<Event>.Filter.In(_ => _.SequenceNumber, numbers);
        var projection = Builders<Event>.Projection.Exclude(_ => _.Content).Exclude(_ => _.ContentHashes).Exclude(_ => _.Revisions);
        var events = await _collection.Find(filter).SortBy(_ => _.SequenceNumber).Project<Event>(projection).ToListAsync(cancellationToken).ConfigureAwait(false);
        return events.Select(_ => new StoredEventMetadata(
            _.SequenceNumber,
            _.Type,
            _.EventSourceType,
            _.EventSourceId,
            _.EventStreamType,
            _.EventStreamId,
            _.Occurred,
            _.CorrelationId,
            _.Causation,
            _.CausedBy,
            _.Tags.Select(tag => new Concepts.Events.Tag(tag)).ToArray(),
            _.Subject ?? new Subject(_.EventSourceId.Value),
            _.EventSource ?? EventSourceName.NotSet)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<AppendedEvent> GetEventAt(EventSequenceNumber sequenceNumber)
    {
        logger.GettingEventAtSequenceNumber(eventSequenceId, sequenceNumber);

        var filter = Builders<Event>.Filter.And(Builders<Event>.Filter.Eq(_ => _.SequenceNumber, sequenceNumber));

        var collection = _collection;
        var @event = await collection.Find(filter)
                                     .SortByDescendingSequenceNumber()
                                     .Limit(1)
                                     .SingleAsync()
                                     .ConfigureAwait(false);
        return await converter.ToAppendedEvent(@event);
    }

    /// <inheritdoc/>
    public async Task<Option<AppendedEvent>> TryGetLastInstanceOfAny(
        EventSourceId eventSourceId,
        IEnumerable<EventTypeId> eventTypes)
    {
        logger.GettingLastInstanceOfAny(eventSequenceId, eventSourceId, eventTypes);
        var anyEventTypes = Builders<Event>.Filter.In(e => e.Type, eventTypes);
        var filter = Builders<Event>.Filter.And(
            anyEventTypes,
            Builders<Event>.Filter.Eq(_ => _.EventSourceId, eventSourceId));

        var collection = _collection;
        var @event = await collection.Find(filter)
                                    .SortByDescendingSequenceNumber()
                                    .Limit(1)
                                    .SingleOrDefaultAsync()
                                    .ConfigureAwait(false);
        return @event is null
            ? Option<AppendedEvent>.None()
            : await converter.ToAppendedEvent(@event);
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetFromSequenceNumber(
        EventSequenceNumber sequenceNumber,
        EventSourceId? eventSourceId = null,
        EventSourceType? eventSourceType = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = null,
        IEnumerable<Concepts.Events.Tag>? tags = default,
        CancellationToken cancellationToken = default)
    {
        return ReadFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, nameof(GetFromSequenceNumber), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<IEventCursor> GetRange(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Concepts.Events.Tag>? tags = default, CancellationToken cancellationToken = default) =>
        GetRange(start, end, eventSourceId, eventTypes, tags, null, null, cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetRangeWithHistory(EventSequenceNumber start, EventSequenceNumber end, EventSourceId? eventSourceId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Concepts.Events.Tag>? tags = default, CancellationToken cancellationToken = default) =>
        ReadRange(start, end, eventSourceId, eventTypes, tags, null, null, nameof(GetRangeWithHistory), cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetFromSequenceNumberWithHistory(EventSequenceNumber sequenceNumber, EventSourceId? eventSourceId = default, EventSourceType? eventSourceType = default, EventStreamType? eventStreamType = default, EventStreamId? eventStreamId = default, IEnumerable<EventType>? eventTypes = default, IEnumerable<Concepts.Events.Tag>? tags = default, CancellationToken cancellationToken = default) =>
        ReadFromSequenceNumber(sequenceNumber, eventSourceId, eventSourceType, eventStreamType, eventStreamId, eventTypes, tags, nameof(GetFromSequenceNumberWithHistory), cancellationToken);

    /// <inheritdoc/>
    public Task<IEventCursor> GetRange(
        EventSequenceNumber start,
        EventSequenceNumber end,
        EventSourceId? eventSourceId,
        IEnumerable<EventType>? eventTypes,
        IEnumerable<Concepts.Events.Tag>? tags,
        EventSourceType? eventSourceType,
        EventStreamType? eventStreamType,
        CancellationToken cancellationToken)
    {
        return ReadRange(start, end, eventSourceId, eventTypes, tags, eventSourceType, eventStreamType, nameof(GetRange), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task<IEventCursor> GetEventsWithLimit(
        EventSequenceNumber start,
        int limit,
        EventSourceId? eventSourceId = default,
        EventStreamType? eventStreamType = default,
        EventStreamId? eventStreamId = default,
        IEnumerable<EventType>? eventTypes = default,
        IEnumerable<Concepts.Events.Tag>? tags = default,
        CancellationToken cancellationToken = default)
    {
        // MongoDB treats a limit of zero as no limit, so asking for no events has to be answered here.
        if (limit < 1)
        {
            return new MaterializedEventCursor([]);
        }

        logger.GettingRange(eventSequenceId, start, EventSequenceNumber.Unavailable);

        var collection = _collection;
        var filters = new List<FilterDefinition<Event>>
            {
                Builders<Event>.Filter.Gte(_ => _.SequenceNumber, start)
            };

        if (eventSourceId?.IsSpecified == true)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId));
        }

        if (eventStreamType?.IsAll == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamType, eventStreamType));
        }

        if (eventStreamId?.IsDefault == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamId, eventStreamId));
        }

        if (eventTypes?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }

        if (tags?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.AnyIn(e => e.Tags, tags.Select(_ => _.Value).ToArray()));
        }

        var filter = Builders<Event>.Filter.And([.. filters]);

        var cursor = await collection.Find(filter, _cursorFindOptions)
                                     .SortByAscendingSequenceNumber()
                                     .Limit(limit)
                                     .ToCursorAsync(cancellationToken)
                                     .ConfigureAwait(false);
        return CreateEventCursor(cursor, nameof(GetEventsWithLimit), cancellationToken);
    }

    /// <inheritdoc/>
    public async Task ReplaceGenerationContent(EventSequenceNumber sequenceNumber, IDictionary<EventTypeGeneration, ExpandoObject> content)
    {
        var filter = Builders<Event>.Filter.Eq(e => e.SequenceNumber, sequenceNumber);
        var existingEvent = await _collection.Find(filter).SingleAsync().ConfigureAwait(false);

        var generationalContent = new Dictionary<string, BsonDocument>();
        foreach (var (generation, expandoContent) in content)
        {
            var schema = await ResolveSchemaForSerialization(existingEvent.Type, generation);
            generationalContent[generation.ToString()] = SerializeContent(expandoContent, schema);
        }

        var update = Builders<Event>.Update.Set(e => e.Content, generationalContent);
        await _collection.UpdateOneAsync(filter, update).ConfigureAwait(false);
    }

    /// <inheritdoc/>
    public async Task EnsureIndexes()
    {
        await database.EnsureIndexesForEventSequence(eventSequenceId).ConfigureAwait(false);
        await ReceiptCollection.EnsureIndexesAsync(EffectReceiptIndexes.ToArray()).ConfigureAwait(false);
        await _collection.EnsureIndexesAsync(SequenceIndexes.ToArray()).ConfigureAwait(false);
    }

    /// <summary>
    /// Builds replacement content from the original metadata without causation property values.
    /// </summary>
    /// <param name="originalRawEvent">The event being redacted.</param>
    /// <param name="reason">The reason for redaction.</param>
    /// <returns>Content describing the redacted event without causation property values.</returns>
    internal static RedactionEventContent CreateRedactionContent(Event originalRawEvent, RedactionReason reason) =>
        RedactionEventContent.FromOriginal(reason, originalRawEvent.Type, originalRawEvent.Occurred, originalRawEvent.CorrelationId, originalRawEvent.Causation, originalRawEvent.CausedBy);

    /// <summary>
    /// Creates a MongoDB update model replacing an event with redaction content and clearing its revisions and hashes.
    /// </summary>
    /// <param name="originalRawEvent">The event being redacted.</param>
    /// <param name="reason">The redaction reason.</param>
    /// <param name="redactionCorrelationId">The redaction correlation identifier.</param>
    /// <param name="redactionCausation">The redaction causation chain.</param>
    /// <param name="redactionCausedByChain">The redaction caused-by identity chain.</param>
    /// <param name="redactionOccurred">When the redaction occurred.</param>
    /// <param name="jsonSerializerOptions">Options for serializing the replacement content.</param>
    /// <returns>The in-place replacement update.</returns>
    internal static UpdateOneModel<Event> CreateRedactionUpdateModelFor(
        Event originalRawEvent,
        RedactionReason reason,
        CorrelationId redactionCorrelationId,
        IEnumerable<Causation> redactionCausation,
        IEnumerable<IdentityId> redactionCausedByChain,
        DateTimeOffset redactionOccurred,
        JsonSerializerOptions jsonSerializerOptions)
    {
        var content = CreateRedactionContent(originalRawEvent, reason);
        var document = EventContentBson.FromJson(JsonSerializer.Serialize(content.ToPayload(), jsonSerializerOptions));
        var generationalContent = new Dictionary<string, BsonDocument>
        {
            { EventTypeGeneration.First.ToString(), document }
        };

        return new UpdateOneModel<Event>(
            Builders<Event>.Filter.Eq(e => e.SequenceNumber, originalRawEvent.SequenceNumber) &
            Builders<Event>.Filter.Ne(e => e.Type, GlobalEventTypes.Redaction),
            Builders<Event>.Update
                .Set(e => e.Type, GlobalEventTypes.Redaction)
                .Set(e => e.Content, generationalContent)
                .Set(e => e.Occurred, redactionOccurred)
                .Set(e => e.CorrelationId, redactionCorrelationId)
                .Set(e => e.Causation, redactionCausation)
                .Set(e => e.CausedBy, redactionCausedByChain)
                .Set(e => e.Revisions, [])
                .Set(e => e.ContentHashes, new Dictionary<string, string>()));
    }

    /// <summary>
    /// Preserve uncertain writes; only pre-write failures and aborted transactions prove absence.
    /// </summary>
    /// <param name="error">The append failure.</param>
    /// <param name="writeIssued">Whether the insert was issued.</param>
    /// <returns>The original error, or proof that the attempted events were not committed.</returns>
    internal static Exception ClassifyAppendFailure(Exception error, bool writeIssued) =>
        !writeIssued || (error is MongoException mongo && !mongo.HasErrorLabel("UnknownTransactionCommitResult") && mongo.HasErrorLabel("TransientTransactionError"))
            ? new EventsNotCommitted(error)
            : error;

    /// <summary>
    /// Classifies a single-event append failure independently of transaction settlement.
    /// </summary>
    /// <param name="error">The append failure.</param>
    /// <param name="writeIssued">Whether the insert was issued.</param>
    /// <returns>The original error or proof that the insert was rejected.</returns>
    internal static Exception ClassifySingleAppendFailure(Exception error, bool writeIssued)
    {
        // MongoDB server error_codes.yml names 121 (DocumentValidationFailure) and 10334 (BSONObjectTooLarge):
        // https://github.com/mongodb/mongo/blob/r8.0.0/src/mongo/base/error_codes.yml
        // Legacy size uasserts 17419/17420 reject before updateDocument/insertDocument:
        // https://github.com/mongodb/mongo/blob/r2.6.0/src/mongo/db/ops/update.cpp#L750-L753
        // https://github.com/mongodb/mongo/blob/r2.6.0/src/mongo/db/ops/update.cpp#L885-L887
        if (error is MongoWriteException
            {
                WriteError: { Category: ServerErrorCategory.Uncategorized, Code: 121 or 10334 or 17419 or 17420 },
                WriteConcernError: null
            } write && !write.HasErrorLabel("UnknownTransactionCommitResult"))
        {
            return new EventsNotCommitted(error);
        }
        return ClassifyAppendFailure(error, writeIssued);
    }

    static UpdateOneModel<Event> ClearRedactedHistory(EventSequenceNumber sequenceNumber)
    {
        IDictionary<string, string> noHashes = new Dictionary<string, string>();
        var filter = Builders<Event>.Filter;
        return new(
            filter.Eq(e => e.SequenceNumber, sequenceNumber) &
            filter.Eq(e => e.Type, GlobalEventTypes.Redaction) &
            (filter.SizeGt(e => e.Revisions, 0) | filter.Ne(e => e.ContentHashes, noHashes)),
            Builders<Event>.Update.Set(e => e.Revisions, []).Set(e => e.ContentHashes, noHashes));
    }

    static EventSequenceNumber ToEventSequenceNumber(BsonValue value)
    {
        var sequenceNumber = Convert.ToUInt64(value.ToDecimal());
        return new EventSequenceNumber(sequenceNumber);
    }

    static BsonDocument CreateHistogramGroup(HistogramResolution resolution)
    {
        var unit = resolution switch
        {
            HistogramResolution.Minute => "minute",
            HistogramResolution.Hour => "hour",
            HistogramResolution.Day => "day",
            HistogramResolution.Week => "week",
            HistogramResolution.Month => "month",
            _ => "hour"
        };

        // Resolve the convention-mapped field name; a wrong name silently buckets every event under null.
        var occurredElementName = BsonClassMap.LookupClassMap(typeof(Event))
            .GetMemberMap(nameof(Event.Occurred))
            .ElementName;

        return new BsonDocument
        {
            {
                "_id", new BsonDocument("$dateTrunc", new BsonDocument
                {
                    { "date", $"${occurredElementName}" },
                    { "unit", unit },
                    { "startOfWeek", "monday" }
                })
            },
            { "count", new BsonDocument("$sum", 1) }
        };
    }

    /// <summary>
    /// Build the MongoDB filter for a set of query criteria.
    /// </summary>
    /// <param name="criteria">The <see cref="EventSequenceQueryCriteria"/> to translate.</param>
    /// <returns>A filter matching every event when the criteria narrows nothing.</returns>
    static FilterDefinition<Event> CreateFilterFor(EventSequenceQueryCriteria criteria)
    {
        var filters = new List<FilterDefinition<Event>>();

        if (criteria.HasEventSourceId)
        {
            filters.Add(Builders<Event>.Filter.Eq(_ => _.EventSourceId, criteria.EventSourceId));
        }

        if (criteria.HasEventSourceType)
        {
            filters.Add(Builders<Event>.Filter.Eq(_ => _.EventSourceType, criteria.EventSourceType));
        }

        if (criteria.HasEventStreamType)
        {
            filters.Add(Builders<Event>.Filter.Eq(_ => _.EventStreamType, criteria.EventStreamType));
        }

        if (criteria.HasCorrelationId)
        {
            filters.Add(Builders<Event>.Filter.Eq(_ => _.CorrelationId, criteria.CorrelationId));
        }

        if (criteria.HasEventTypes)
        {
            filters.Add(Builders<Event>.Filter.In(_ => _.Type, criteria.EventTypes!.Select(_ => _.Id).ToArray()));
        }

        if (criteria.HasTags)
        {
            filters.Add(Builders<Event>.Filter.AnyIn(_ => _.Tags, criteria.Tags!.Select(_ => _.Value).ToArray()));
        }

        if (criteria.HasNamedTags)
        {
            var namedTagFilters = criteria.NamedTags!.Select(criterion =>
            {
                var tagFilter = Builders<NamedTagDocument>.Filter.Eq(_ => _.Name, criterion.Name.Value);
                if (criterion.Values is not null)
                {
                    tagFilter &= Builders<NamedTagDocument>.Filter.In(_ => _.Value, criterion.Values);
                }

                return Builders<Event>.Filter.ElemMatch(_ => _.NamedTags, tagFilter);
            });
            filters.Add(Builders<Event>.Filter.Or(namedTagFilters));
        }

        if (criteria.OccurredFrom is not null)
        {
            filters.Add(Builders<Event>.Filter.Gte(_ => _.Occurred, criteria.OccurredFrom.Value));
        }

        if (criteria.OccurredTo is not null)
        {
            filters.Add(Builders<Event>.Filter.Lt(_ => _.Occurred, criteria.OccurredTo.Value));
        }

        return filters.Count == 0
            ? FilterDefinition<Event>.Empty
            : Builders<Event>.Filter.And([.. filters]);
    }

    async Task<JsonSchema> ResolveSchemaForSerialization(EventTypeId eventTypeId, EventTypeGeneration generation)
    {
        try
        {
            return (await eventTypesStorage.GetFor(eventTypeId, generation)).Schema;
        }
        catch (Exception exception) when (exception is MissingEventSchemaForEventType or UnknownEventType)
        {
            // Historical content can outlive its schema. Serialize it without another generation's metadata.
            return new JsonSchema();
        }
    }

    BsonDocument SerializeContent(ExpandoObject content, JsonSchema schema) =>
        EventContentBson.FromJson(JsonSerializer.Serialize(expandoObjectConverter.ToJsonObject(content, schema), jsonSerializerOptions), schema);

    async Task<IEventCursor> ReadFromSequenceNumber(
        EventSequenceNumber sequenceNumber,
        EventSourceId? eventSourceId,
        EventSourceType? eventSourceType,
        EventStreamType? eventStreamType,
        EventStreamId? eventStreamId,
        IEnumerable<EventType>? eventTypes,
        IEnumerable<Concepts.Events.Tag>? tags,
        string operation,
        CancellationToken cancellationToken)
    {
        logger.GettingFromSequenceNumber(eventSequenceId, sequenceNumber);

        var collection = _collection;
        var filters = new List<FilterDefinition<Event>>
            {
                Builders<Event>.Filter.Gte(_ => _.SequenceNumber, sequenceNumber)
            };

        if (eventSourceId?.IsSpecified == true)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId));
        }

        if (eventSourceType?.IsDefaultOrUnspecified == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceType, eventSourceType));
        }

        if (eventStreamType?.IsAll == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamType, eventStreamType));
        }

        if (eventStreamId?.IsDefault == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamId, eventStreamId));
        }

        if (eventTypes?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }

        if (tags?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.AnyIn(e => e.Tags, tags.Select(_ => _.Value).ToArray()));
        }

        var filter = Builders<Event>.Filter.And([.. filters]);
        var cursor = await collection.Find(filter, _cursorFindOptions)
                                     .SortByAscendingSequenceNumber()
                                     .ToCursorAsync(cancellationToken)
                                     .ConfigureAwait(false);
        return CreateEventCursor(cursor, operation, cancellationToken);
    }

    async Task<IEventCursor> ReadRange(
        EventSequenceNumber start,
        EventSequenceNumber end,
        EventSourceId? eventSourceId,
        IEnumerable<EventType>? eventTypes,
        IEnumerable<Concepts.Events.Tag>? tags,
        EventSourceType? eventSourceType,
        EventStreamType? eventStreamType,
        string operation,
        CancellationToken cancellationToken)
    {
        logger.GettingRange(eventSequenceId, start, end);
        var collection = _collection;
        var filters = new List<FilterDefinition<Event>>
            {
                Builders<Event>.Filter.Gte(_ => _.SequenceNumber, start),
                Builders<Event>.Filter.Lte(_ => _.SequenceNumber, end)
            };

        if (eventSourceId?.IsSpecified == true)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceId, eventSourceId));
        }

        if (eventSourceType?.IsDefaultOrUnspecified == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventSourceType, eventSourceType));
        }

        if (eventStreamType?.IsAll == false)
        {
            filters.Add(Builders<Event>.Filter.Eq(e => e.EventStreamType, eventStreamType));
        }

        if (eventTypes?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.In(e => e.Type, eventTypes.Select(_ => _.Id).ToArray()));
        }

        if (tags?.Any() == true)
        {
            filters.Add(Builders<Event>.Filter.AnyIn(e => e.Tags, tags.Select(_ => _.Value).ToArray()));
        }

        var filter = Builders<Event>.Filter.And([.. filters]);

        var cursor = await collection.Find(filter, _cursorFindOptions)
                                     .SortByAscendingSequenceNumber()
                                     .ToCursorAsync(cancellationToken)
                                     .ConfigureAwait(false);
        return CreateEventCursor(cursor, operation, cancellationToken);
    }

    EventCursor CreateEventCursor(IAsyncCursor<Event> cursor, string operation, CancellationToken cancellationToken) => new(converter, cursor, cancellationToken)
    {
        MaxBytesPerReadBatch = MaxBytesPerReadBatch,
        ReadBatchMetrics = EventReadBatchMetrics.Kernel,
        ReadOperation = operation
    };

    async Task<DuplicateEventSequenceNumber> AbortAndResolveNextAvailableSequenceNumber(IClientSessionHandle session)
    {
        await AbortReceiptTransaction(session).ConfigureAwait(false);
        var highest = await ReadTailSequenceNumber(FilterDefinition<Event>.Empty).ConfigureAwait(false);
        var nextAvailableSequenceNumber = highest?.Next() ?? EventSequenceNumber.First;
        return new DuplicateEventSequenceNumber(nextAvailableSequenceNumber);
    }

    async Task SaveState(Chronicle.Storage.EventSequences.EventSequenceState state, IClientSessionHandle? session, CancellationToken cancellationToken)
    {
        var collection = database.GetCollection<EventSequenceState>(WellKnownCollectionNames.EventSequences);
        var filter = Builders<EventSequenceState>.Filter.Eq(new StringFieldDefinition<EventSequenceState, string>("_id"), eventSequenceId);

        var stateForStorage = state.ToMongoDB();
        var update = Builders<EventSequenceState>.Update
            .Set(_ => _.SequenceNumber, stateForStorage.SequenceNumber)
            .Set(_ => _.TailSequenceNumberPerEventType, stateForStorage.TailSequenceNumberPerEventType)
            .Set(_ => _.ConstraintIndexWatermark, stateForStorage.ConstraintIndexWatermark)
            .Set(_ => _.ConstraintIndexCatchUpBelow, stateForStorage.ConstraintIndexCatchUpBelow)
            .Set(_ => _.ConstraintIndexCatchUpRefusing, stateForStorage.ConstraintIndexCatchUpRefusing)
            .Set(_ => _.MutationEpoch, stateForStorage.MutationEpoch);

        var options = new UpdateOptions { IsUpsert = true };
        if (session is null)
        {
            // The merge still needs to discover this sequence after a primary election, even if later snapshots fail.
            // A fenced save already has majority write concern at the transaction level.
            if (Chronicle.EventSequences.EventSequence.IsBranchSequenceRegistration(state))
            {
                collection = collection.WithWriteConcern(WriteConcern.WMajority);
            }

            await collection.UpdateOneAsync(filter, update, options, cancellationToken).ConfigureAwait(false);
            return;
        }

        await collection.UpdateOneAsync(session, filter, update, options, cancellationToken).ConfigureAwait(false);
    }

    async Task<EventSequenceNumber?> ReadTailSequenceNumber(FilterDefinition<Event> filter) =>
        await _collection.Find(filter)
            .SortByDescendingSequenceNumber()
            .Limit(1)
            .Project(_ => _.SequenceNumber)
            .SingleOrDefaultAsync()
            .ConfigureAwait(false);
}
