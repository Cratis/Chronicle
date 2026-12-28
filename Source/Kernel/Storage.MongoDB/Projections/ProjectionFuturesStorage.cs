// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Storage.Projections;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using ProjectionFutureMongo = Cratis.Chronicle.Storage.MongoDB.Projections.ProjectionFuture;

namespace Cratis.Chronicle.Storage.MongoDB.Projections;

/// <summary>
/// Represents a MongoDB implementation of <see cref="IProjectionFuturesStorage"/>.
/// </summary>
/// <param name="database">The <see cref="IEventStoreNamespaceDatabase"/> to use.</param>
/// <param name="jsonSerializerOptions">The JSON serializer options.</param>
public class ProjectionFuturesStorage(IEventStoreNamespaceDatabase database, JsonSerializerOptions jsonSerializerOptions) : IProjectionFuturesStorage
{
    readonly IMongoCollection<ProjectionFutureMongo> _collection = database.GetCollection<ProjectionFutureMongo>(WellKnownCollectionNames.ProjectionFutures);
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();

    /// <summary>Gets the indexes for listing and finding projection futures.</summary>
    internal static IReadOnlyList<CreateIndexModel<ProjectionFutureMongo>> Indexes { get; } =
    [
        new(
            Builders<ProjectionFutureMongo>.IndexKeys.Ascending(future => future.ProjectionId),
            new CreateIndexOptions { Name = "projectionId", Background = true }),
        new(
            Builders<ProjectionFutureMongo>.IndexKeys
                .Ascending(future => future.ProjectionId)
                .Ascending(future => future.ParentPath)
                .Ascending(future => future.CanonicalParentKey),
            new CreateIndexOptions { Name = "projectionId_parentPath_canonicalParentKey", Background = true }),
        new(
            Builders<ProjectionFutureMongo>.IndexKeys
                .Ascending(future => future.ProjectionId)
                .Ascending(future => future.State),
            new CreateIndexOptions { Name = "projectionId_state", Background = true })
    ];

    static FilterDefinition<ProjectionFutureMongo> Pending { get; } = Builders<ProjectionFutureMongo>.Filter.Or(
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.State, null),
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.State, 0),
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.State, ProjectionFutureMongo.PendingReferenceState));

    static FilterDefinition<ProjectionFutureMongo> Parked { get; } = Builders<ProjectionFutureMongo>.Filter.In(
        f => f.State,
        [ProjectionFutureMongo.ParkedState, ProjectionFutureMongo.ParkedReferenceState]);

    static FilterDefinition<ProjectionFutureMongo> References { get; } = Builders<ProjectionFutureMongo>.Filter.In(
        f => f.State,
        [ProjectionFutureMongo.PendingReferenceState, ProjectionFutureMongo.ParkedReferenceState]);

    static FilterDefinition<ProjectionFutureMongo> NotStripped { get; } = Builders<ProjectionFutureMongo>.Filter.Ne(f => f.Stripped, true);

    /// <inheritdoc/>
    public async Task Save(ProjectionId projectionId, Concepts.Projections.ProjectionFuture future)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Id, future.Id));

        // One write decides from the stored state whether the row stays parked, so saving cannot undo a concurrent parking.
        var state = Element(nameof(ProjectionFutureMongo.State));
        var parked = new BsonDocument
        {
            { state, future.IsReference ? ProjectionFutureMongo.ParkedReferenceState : ProjectionFutureMongo.ParkedState },
            { Element(nameof(ProjectionFutureMongo.ParkedAt)), Stored(nameof(ProjectionFutureMongo.ParkedAt)) },
            { Element(nameof(ProjectionFutureMongo.ParkReason)), Stored(nameof(ProjectionFutureMongo.ParkReason)) }
        };
        var isParked = new BsonDocument("$in", new BsonArray { $"${state}", new BsonArray { ProjectionFutureMongo.ParkedState, ProjectionFutureMongo.ParkedReferenceState } });
        var saved = new BsonDocument("$mergeObjects", new BsonArray
        {
            Literal(future.ToMongoDB(jsonSerializerOptions).ToBsonDocument()),
            Condition(isParked, parked, new BsonDocument())
        });
        var isStripped = Equal(Stored(nameof(ProjectionFutureMongo.Stripped)), true);
        await _collection.UpdateOneAsync(
            filter,
            Pipeline(new BsonDocument("$replaceWith", Condition(isStripped, "$$ROOT", saved))),
            new UpdateOptions { IsUpsert = true });
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Concepts.Projections.ProjectionFuture>> GetForProjection(ProjectionId projectionId)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Pending);

        var cursor = await _collection.FindAsync(filter);
        var documents = await cursor.ToListAsync();

        return documents.Select(future => future.ToKernel(jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<int> Park(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        await EnsureIndexes();

        // Update only: never an upsert, so parking a future that was resolved elsewhere does not bring it back.
        var result = await _collection.UpdateOneAsync(
            Document(projectionId, futureId) & Pending,
            Pipeline(new BsonDocument("$set", new BsonDocument
            {
                {
                    Element(nameof(ProjectionFutureMongo.State)),
                    Condition(
                        Equal(Stored(nameof(ProjectionFutureMongo.State)), ProjectionFutureMongo.PendingReferenceState),
                        ProjectionFutureMongo.ParkedReferenceState,
                        ProjectionFutureMongo.ParkedState)
                },
                { Element(nameof(ProjectionFutureMongo.ParkedAt)), LiteralFor(nameof(ProjectionFutureMongo.ParkedAt), at) },
                { Element(nameof(ProjectionFutureMongo.ParkReason)), Literal(reason.Value) }
            })));

        return (int)result.MatchedCount;
    }

    /// <inheritdoc/>
    public async Task<int> Readmit(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds, DateTimeOffset at)
    {
        var ids = futureIds.ToArray();
        if (ids.Length == 0)
        {
            return 0;
        }

        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var result = await _collection.UpdateManyAsync(
            filters.Eq(f => f.ProjectionId, projectionId) & filters.In(f => f.Id, ids) & Parked & NotStripped,
            Pipeline(
                new BsonDocument("$set", new BsonDocument
                {
                    {
                        Element(nameof(ProjectionFutureMongo.State)),
                        Condition(
                            Equal(Stored(nameof(ProjectionFutureMongo.State)), ProjectionFutureMongo.ParkedReferenceState),
                            ProjectionFutureMongo.PendingReferenceState,
                            "$$REMOVE")
                    },
                    { Element(nameof(ProjectionFutureMongo.Created)), LiteralFor(nameof(ProjectionFutureMongo.Created), at) }
                }),
                new BsonDocument("$unset", new BsonArray { Element(nameof(ProjectionFutureMongo.ParkedAt)), Element(nameof(ProjectionFutureMongo.ParkReason)) })));

        return (int)result.MatchedCount;
    }

    /// <inheritdoc/>
    public async Task<int> ConvertToReference(ProjectionId projectionId, Concepts.Projections.ProjectionFuture reference)
    {
        ProjectionFutureReferenceHasNoEventSequence.ThrowIfMissing(projectionId, reference);
        await EnsureIndexes();
        var document = (reference with { IsReference = true }).ToMongoDB(jsonSerializerOptions).ToBsonDocument();

        // The reference replaces the whole document, so nothing the document held survives except what is kept by name.
        var kept = new BsonDocument
        {
            { Element(nameof(ProjectionFutureMongo.Created)), Stored(nameof(ProjectionFutureMongo.Created)) },
            { Element(nameof(ProjectionFutureMongo.ParkedAt)), Stored(nameof(ProjectionFutureMongo.ParkedAt)) },
            { Element(nameof(ProjectionFutureMongo.ParkReason)), Stored(nameof(ProjectionFutureMongo.ParkReason)) },
            {
                Element(nameof(ProjectionFutureMongo.State)),
                Condition(
                    Equal(Stored(nameof(ProjectionFutureMongo.State)), ProjectionFutureMongo.ParkedState),
                    ProjectionFutureMongo.ParkedReferenceState,
                    ProjectionFutureMongo.PendingReferenceState)
            }
        };
        var result = await _collection.UpdateOneAsync(
            Document(projectionId, reference.Id) & !References & NotStripped,
            Pipeline(new BsonDocument("$replaceWith", new BsonDocument("$mergeObjects", new BsonArray { Literal(document), kept }))));

        return (int)result.MatchedCount;
    }

    /// <inheritdoc/>
    public async Task<int> StripAndPark(ProjectionId projectionId, ProjectionFutureId futureId, ParkReason reason, DateTimeOffset at)
    {
        await EnsureIndexes();
        var @event = Element(nameof(ProjectionFutureMongo.Event));
        var eventMap = BsonClassMap.LookupClassMap(typeof(Event));
        var content = eventMap.GetMemberMap(nameof(Event.Content)).ElementName;
        var eventSourceId = eventMap.GetMemberMap(nameof(Event.EventSourceId)).ElementName;
        var result = await _collection.UpdateOneAsync(
            Document(projectionId, futureId) & !References & NotStripped,
            Pipeline(
                new BsonDocument("$set", new BsonDocument
                {
                    { Element(nameof(ProjectionFutureMongo.State)), ProjectionFutureMongo.ParkedState },
                    {
                        Element(nameof(ProjectionFutureMongo.ParkedAt)),
                        Condition(
                            Equal(Stored(nameof(ProjectionFutureMongo.State)), ProjectionFutureMongo.ParkedState),
                            Stored(nameof(ProjectionFutureMongo.ParkedAt)),
                            LiteralFor(nameof(ProjectionFutureMongo.ParkedAt), at))
                    },
                    { Element(nameof(ProjectionFutureMongo.ParkReason)), Literal(reason.Value) },
                    { Element(nameof(ProjectionFutureMongo.Stripped)), true },
                    { $"{@event}.{content}", Literal(new BsonDocument()) },
                    { $"{@event}.{eventSourceId}", Literal(string.Empty) },
                    { Element(nameof(ProjectionFutureMongo.ParentKey)), Literal(BsonNull.Value) }
                }),
                new BsonDocument("$unset", new BsonArray { Element(nameof(ProjectionFutureMongo.Context)), Element(nameof(ProjectionFutureMongo.CanonicalParentKey)) })));

        return (int)result.MatchedCount;
    }

    /// <inheritdoc/>
    public async Task<StoredFutureSubject?> GetStoredSubject(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        await EnsureIndexes();
        var row = await _collection
            .Find(Document(projectionId, futureId))
            .Project(f => new { f.Context, f.Event.EventSourceId })
            .FirstOrDefaultAsync();
        if (row is null)
        {
            return null;
        }

        var context = row.Context is null ? null : JsonSerializer.Deserialize<EventContext>(EventContentBson.ToJson(row.Context), jsonSerializerOptions);
        return StoredFutureSubject.From(context, row.EventSourceId);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedProjectionFuture>> GetParked(ProjectionId projectionId, int skip, int take)
    {
        // MongoDB treats a limit of zero as no limit.
        if (take <= 0)
        {
            return [];
        }

        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Parked);

        var documents = await _collection
            .Find(filter)
            .SortBy(f => f.Id)
            .Skip(skip)
            .Limit(take)
            .ToListAsync();

        return documents.Select(ToParkedFuture).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureScanEntry>> GetParkedAfter(ProjectionId projectionId, ProjectionFutureId? after, int take)
    {
        // MongoDB treats a limit of zero as no limit.
        if (take <= 0)
        {
            return [];
        }

        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var filter = filters.Eq(f => f.ProjectionId, projectionId) & Parked;
        if (after is not null)
        {
            filter &= filters.Gt(f => f.Id, after);
        }

        var documents = await _collection
            .Find(filter)
            .SortBy(f => f.Id)
            .Limit(take)
            .Project(f => new { f.Id, f.Event.EventSequenceId, f.State, f.Stripped })
            .ToListAsync();

        return documents.Select(document => new ParkedFutureScanEntry(
            document.Id,
            document.EventSequenceId,
            document.State == ProjectionFutureMongo.ParkedState && document.Stripped != true)).ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedProjectionFuture>> GetParkedByIds(ProjectionId projectionId, IEnumerable<ProjectionFutureId> futureIds)
    {
        var ids = futureIds.ToArray();
        if (ids.Length == 0)
        {
            return [];
        }

        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var documents = await _collection.Find(filters.Eq(f => f.ProjectionId, projectionId) & filters.In(f => f.Id, ids) & Parked).ToListAsync();
        return documents.Select(ToParkedFuture).ToArray();
    }

    /// <inheritdoc/>
    public async Task<DateTimeOffset?> GetOldestParkedAt(ProjectionId projectionId)
    {
        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        return await _collection
            .Find(filters.Eq(f => f.ProjectionId, projectionId) & Parked)
            .SortBy(f => f.ParkedAt)
            .Limit(1)
            .Project(f => f.ParkedAt)
            .FirstOrDefaultAsync();
    }

    /// <inheritdoc/>
    public async Task<int> CountParked(ProjectionId projectionId)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Parked);

        return (int)await _collection.CountDocumentsAsync(filter);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<ParkedFutureReference>> GetParkedIdsForEvent(ProjectionId projectionId, EventSequenceNumber sequenceNumber)
    {
        await EnsureIndexes();
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Event.EventSequenceId, sequenceNumber),
            Parked);

        var documents = await _collection.Find(filter).ToListAsync();
        return documents
            .Select(document => new ParkedFutureReference(
                document.Id,
                new Concepts.Events.EventType(document.Event.EventType.Id, document.Event.EventType.Generation),
                document.EventSequence is { } eventSequence ? new(eventSequence) : null,
                ProjectionFutureMongo.IsReference(document.State),
                document.Stripped == true ? null : document.Event.EventSourceId,
                document.Stripped == true))
            .ToArray();
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<Concepts.Projections.ProjectionFuture>> GetAwaiting(ProjectionId projectionId, PropertyPath parentPath, string canonicalKey)
    {
        await EnsureIndexes();
        var filters = Builders<ProjectionFutureMongo>.Filter;
        var filter = filters.Eq(f => f.ProjectionId, projectionId) &
            filters.Eq(f => f.ParentPath, parentPath.Path) &
            filters.In(f => f.CanonicalParentKey, [canonicalKey, null]) &
            Pending;
        var documents = await _collection.Find(filter).ToListAsync();

        return documents.Select(future => future.ToKernel(jsonSerializerOptions)).ToArray();
    }

    /// <inheritdoc/>
    public async Task Remove(ProjectionId projectionId, ProjectionFutureId futureId)
    {
        var filter = Builders<ProjectionFutureMongo>.Filter.And(
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId),
            Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Id, futureId));

        await _collection.DeleteOneAsync(filter);
    }

    /// <inheritdoc/>
    public async Task RemoveAllForProjection(ProjectionId projectionId)
    {
        var filter = Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId);

        await _collection.DeleteManyAsync(filter);
    }

    static FilterDefinition<ProjectionFutureMongo> Document(ProjectionId projectionId, ProjectionFutureId futureId) =>
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.ProjectionId, projectionId) &
        Builders<ProjectionFutureMongo>.Filter.Eq(f => f.Id, futureId);

    static PipelineUpdateDefinition<ProjectionFutureMongo> Pipeline(params BsonDocument[] stages) => new(stages);

    static BsonMemberMap Member(string name) => BsonClassMap.LookupClassMap(typeof(ProjectionFutureMongo)).GetMemberMap(name);

    static string Element(string member) => Member(member).ElementName;

    static BsonValue Stored(string member) => $"${Element(member)}";

    static BsonDocument LiteralFor(string member, object value) => Literal(Member(member).GetSerializer().ToBsonValue(value));

    static BsonDocument Literal(BsonValue value) =>

        // Stored values can start with a dollar sign, which a pipeline would otherwise read as a field path.
        new("$literal", value);

    static BsonDocument Equal(BsonValue left, BsonValue right) => new("$eq", new BsonArray { left, right });

    static BsonDocument Condition(BsonValue condition, BsonValue whenTrue, BsonValue whenFalse) => new("$cond", new BsonArray { condition, whenTrue, whenFalse });

    ParkedProjectionFuture ToParkedFuture(ProjectionFutureMongo document) => new(
        document.ToKernel(jsonSerializerOptions),
        new ParkReason(document.ParkReason ?? string.Empty),
        document.ParkedAt ?? document.Created);

    Task EnsureIndexes() => _collection.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray());
}
