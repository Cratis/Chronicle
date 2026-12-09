// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Stores monotonic inventory facts in the physical read-model database.
/// </summary>
public class SinkProvenanceStorage : ISinkProvenanceStorage
{
    const string Marker = "protected";
    const string State = "inventory";
    readonly Func<IMongoCollection<BsonDocument>> _getCollection;

    /// <summary>
    /// Initializes storage for a specific database handle.
    /// </summary>
    /// <param name="database">The database used by the sink.</param>
    public SinkProvenanceStorage(IMongoDatabase database)
    {
        var collection = GetCollection(database);
        _getCollection = () => collection;
    }

    /// <summary>
    /// Initializes storage that resolves the current database once per operation.
    /// </summary>
    /// <param name="resolveDatabase">The resolver for the sink's current database.</param>
    internal SinkProvenanceStorage(Func<IMongoDatabase> resolveDatabase) => _getCollection = () => GetCollection(resolveDatabase());

    /// <inheritdoc/>
    public async Task<SinkProvenanceState> ReadState() => await ReadState(_getCollection());

    /// <inheritdoc/>
    public async Task<SinkProvenanceState> CompleteInventory(bool restrictedEvidence)
    {
        var collection = _getCollection();
        var state = await ReadState(collection);
        if (state.IsComplete) return state;
        var update = Builders<BsonDocument>.Update.Set("inventoryVersion", SinkProvenanceState.CurrentInventoryVersion);
        var restricted = restrictedEvidence || state.Restricted;
        if (restricted)
        {
            await RecordMarker(collection);
            update = update.Set("restricted", true);
        }
        await collection.UpdateOneAsync(
            new BsonDocument { { "_id", State }, { "version", 1 }, { "inventoryVersion", 0 } }, update);
        var committed = await ReadState(collection);
        if (!committed.IsComplete) throw Unavailable();
        return committed;
    }

    /// <inheritdoc/>
    public async Task<bool> IsQuarantined() => (await ReadState()).Restricted;

    /// <inheritdoc/>
    public async Task MarkQuarantined()
    {
        var collection = _getCollection();
        await ReadState(collection);
        await collection.UpdateOneAsync(new BsonDocument("_id", State), Builders<BsonDocument>.Update.Set("restricted", true));
        await RecordMarker(collection);
        if (!(await ReadState(collection)).Restricted) throw Unavailable();
    }

    static IMongoCollection<BsonDocument> GetCollection(IMongoDatabase database) => database
        .GetCollection<BsonDocument>(SinkProvenanceNames.Metadata)
        .WithReadPreference(ReadPreference.Primary)
        .WithReadConcern(ReadConcern.Majority)
        .WithWriteConcern(WriteConcern.WMajority);

    static async Task<SinkProvenanceState> ReadState(IMongoCollection<BsonDocument> collection)
    {
        var (state, marked) = await Read(collection);
        if (state is null)
        {
            await Bootstrap(collection);
            (state, marked) = await Read(collection);
        }
        if (state is null) throw Unavailable();
        if (marked && !state.Restricted)
        {
            await collection.UpdateOneAsync(new BsonDocument("_id", State), Builders<BsonDocument>.Update.Set("restricted", true));
            state = state with { Restricted = true };
        }
        return state.Validate();
    }

    static SinkProvenanceState Parse(BsonDocument record)
    {
        if (record.GetValue("version", BsonNull.Value) is not BsonInt32 { Value: 1 } ||
            record.GetValue("inventoryVersion", BsonNull.Value) is not BsonInt32 inventory ||
            record.GetValue("restricted", BsonNull.Value) is not BsonBoolean restricted ||
            record.GetValue("databaseId", BsonNull.Value) is not BsonString id || !Guid.TryParseExact(id.Value, "D", out var databaseId))
        {
            throw Unavailable();
        }
        return new SinkProvenanceState(new(databaseId), inventory.Value, restricted.Value).Validate();
    }

    static bool IsMarker(BsonDocument record) =>
        record.GetValue("version", BsonNull.Value) is BsonInt32 { Value: 1 } &&
        record.GetValue("restricted", BsonNull.Value) is BsonBoolean { Value: true };

    static InvalidOperationException Unavailable() => new("Read-model storage is not available.");

    static async Task RecordMarker(IMongoCollection<BsonDocument> collection)
    {
        try
        {
            await collection.UpdateOneAsync(
                new BsonDocument("_id", Marker),
                Builders<BsonDocument>.Update.SetOnInsert("restricted", true).SetOnInsert("version", 1),
                new UpdateOptions { IsUpsert = true });
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // The read-back validates the concurrently committed marker.
        }
        if (!(await Read(collection)).Marked) throw Unavailable();
    }

    static async Task Bootstrap(IMongoCollection<BsonDocument> collection)
    {
        try
        {
            await collection.UpdateOneAsync(
                new BsonDocument("_id", State),
                Builders<BsonDocument>.Update.SetOnInsert("databaseId", Guid.NewGuid().ToString("D"))
                    .SetOnInsert("version", 1).SetOnInsert("inventoryVersion", 0).SetOnInsert("restricted", false),
                new UpdateOptions { IsUpsert = true });
        }
        catch (MongoWriteException exception) when (exception.WriteError.Category == ServerErrorCategory.DuplicateKey)
        {
            // The committed winner is validated by the caller's read-back.
        }
    }

    static async Task<(SinkProvenanceState? State, bool Marked)> Read(IMongoCollection<BsonDocument> collection)
    {
        var records = await collection.Find(FilterDefinition<BsonDocument>.Empty).Limit(3).ToListAsync();
        SinkProvenanceState? state = null;
        var marked = false;
        foreach (var record in records)
        {
            var id = record.GetValue("_id", BsonNull.Value);
            if (id == Marker && !marked && IsMarker(record)) marked = true;
            else if (id == State && state is null) state = Parse(record);
            else throw Unavailable();
        }
        return (state, marked);
    }
}
