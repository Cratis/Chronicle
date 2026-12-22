// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_ExactlyOnceWrites.given;

/// <summary>
/// Performs the MongoDB operations of the release before applied positions were kept per collection.
/// </summary>
/// <param name="database">The database holding the read model.</param>
/// <param name="readModel">The read model.</param>
public class the_previous_release(IMongoDatabase database, ReadModelDefinition readModel)
{
    readonly string _primary = readModel.ContainerName.Value;

    string Replay => $"replay-{_primary}";

    IMongoCollection<BsonDocument> Ledger => database.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger);

    public Task Record(Key partition, ulong sequenceNumber) =>
        Ledger.InsertOneAsync(new BsonDocument
        {
            { "_id", $"{readModel.Identifier.Value}/{partition}" },
            { "rm", readModel.Identifier.Value },
            { "s", (long)sequenceNumber }
        });

    public async Task Rebuild()
    {
        await database.GetCollection<BsonDocument>(_primary).DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);
        await ForgetPositions();
    }

    public async Task BeginReplay()
    {
        await database.DropCollectionAsync($"{Replay}-promoting");
        await database.GetCollection<BsonDocument>(Replay).DeleteManyAsync(FilterDefinition<BsonDocument>.Empty);
        await ForgetPositions();
    }

    public async Task WriteDuringReplay(Key partition, string documentId, int count, ulong sequenceNumber)
    {
        await database.GetCollection<BsonDocument>(Replay).InsertOneAsync(new BsonDocument { { "_id", documentId }, { "count", count } });
        await Record(partition, sequenceNumber);
    }

    public async Task PromoteReplay(string revertName)
    {
        await database.RenameCollectionAsync(Replay, $"{Replay}-promoting");
        await database.RenameCollectionAsync(_primary, revertName);
        await database.RenameCollectionAsync($"{Replay}-promoting", _primary);
    }

    Task ForgetPositions() => Ledger.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq("rm", readModel.Identifier.Value));
}
