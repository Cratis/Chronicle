// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents the MongoDB collection holding the last event sequence number a <see cref="SinkWriteMode.ExactlyOnce"/> write applied for each partition of a collection.
/// </summary>
/// <remarks>
/// <para>
/// One row per partition and physical collection, in the same database as the read model, written in the same transaction as the document.
/// The rule that decides whether an event is applied is <see cref="ExactlyOnceApplication"/>; this class only stores the positions.
/// </para>
/// <para>
/// A row belongs to the collection holding the document, identified by the collection's UUID, so it follows that collection through
/// a replay promotion and says nothing about any other one. Whoever removes a collection's documents removes its rows.
/// </para>
/// <para>
/// Rows also name their read model, which an earlier release deletes them by when it rebuilds. Rows an earlier release wrote have no
/// collection and are never read; they are deleted with the read model's documents, because that release would read them after a rollback.
/// </para>
/// </remarks>
/// <param name="database">The database that holds the read model and the ledger.</param>
public sealed class AppliedLedger(IMongoDatabase database)
{
    const string CollectionField = "c";
    const string PartitionField = "p";
    const string ReadModelField = "rm";
    const string SequenceNumberField = "s";

    IMongoCollection<BsonDocument> Rows => database.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger);

    /// <summary>
    /// Creates the indexes rows are removed through. Safe to call again; a transaction cannot create them, so call it before one.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task EnsureIndexes() =>
        await Rows.Indexes.CreateManyAsync(
        [
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending(ReadModelField), new CreateIndexOptions { Name = ReadModelField }),
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending(CollectionField), new CreateIndexOptions { Name = CollectionField })
        ]);

    /// <summary>
    /// Fixes the snapshot of a transaction with a cheap read, so that what is looked up afterwards is no older than what the transaction sees.
    /// </summary>
    /// <param name="session">The session of the transaction.</param>
    /// <returns>Awaitable task.</returns>
    public async Task OpenSnapshot(IClientSessionHandle session) =>
        await Rows.Find(session, Builders<BsonDocument>.Filter.Eq("_id", string.Empty)).Limit(1).AnyAsync();

    /// <summary>
    /// Gets the positions bound to a transaction, so that a recorded position commits with the document written in it.
    /// </summary>
    /// <param name="session">The session whose transaction also writes the document.</param>
    /// <param name="readModel">The read model the positions belong to.</param>
    /// <param name="collection">The UUID of the collection holding the document.</param>
    /// <returns>The <see cref="IAppliedPositions"/>.</returns>
    public IAppliedPositions In(IClientSessionHandle session, ReadModelIdentifier readModel, BsonBinaryData collection) =>
        new Positions(Rows, session, readModel, collection);

    /// <summary>
    /// Forgets everything applied to a collection, because its documents are being removed.
    /// </summary>
    /// <param name="collection">The UUID of the collection.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Forget(BsonValue collection) =>
        await Rows.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq(CollectionField, collection));

    /// <summary>
    /// Forgets the positions an earlier release recorded for a read model.
    /// </summary>
    /// <param name="readModel">The read model.</param>
    /// <returns>Awaitable task.</returns>
    public async Task ForgetEarlierReleaseRows(ReadModelIdentifier readModel) =>
        await Rows.DeleteManyAsync(
            Builders<BsonDocument>.Filter.Eq(ReadModelField, readModel.Value) &
            Builders<BsonDocument>.Filter.Exists(CollectionField, false));

    /// <summary>
    /// Forgets the positions of collections that no longer exist.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task ForgetDroppedCollections()
    {
        using var cursor = await Rows.DistinctAsync<BsonValue>(CollectionField, Builders<BsonDocument>.Filter.Exists(CollectionField));
        var recorded = await cursor.ToListAsync();
        if (recorded.Count == 0)
        {
            return;
        }

        // Listed after the recorded ones are read, so that a collection created in between has no rows under consideration.
        var dropped = recorded.Except(await CollectionIdentity.All(database)).ToList();
        if (dropped.Count > 0)
        {
            await Rows.DeleteManyAsync(Builders<BsonDocument>.Filter.In(CollectionField, dropped));
        }
    }

    sealed class Positions(IMongoCollection<BsonDocument> rows, IClientSessionHandle session, ReadModelIdentifier readModel, BsonBinaryData collection) : IAppliedPositions
    {
        public async Task<EventSequenceNumber> Get(Key partition)
        {
            var row = await rows.Find(session, Builders<BsonDocument>.Filter.Eq("_id", IdFor(partition))).FirstOrDefaultAsync();
            return row is not null && row.TryGetValue(SequenceNumberField, out var applied)
                ? (ulong)applied.ToInt64()
                : EventSequenceNumber.Unavailable;
        }

        public async Task Record(Key partition, EventSequenceNumber eventSequenceNumber) =>
            await rows.UpdateOneAsync(
                session,
                Builders<BsonDocument>.Filter.Eq("_id", IdFor(partition)),
                Builders<BsonDocument>.Update
                    .Set(CollectionField, collection)
                    .Set(ReadModelField, readModel.Value)
                    .Max(SequenceNumberField, (long)eventSequenceNumber.Value),
                new UpdateOptions { IsUpsert = true });

        /// <summary>
        /// Gets the identifier of the row for a partition: a document, so that it never equals a row of an earlier release, whose ids are strings.
        /// </summary>
        /// <param name="partition">The partition the row is for.</param>
        /// <returns>The identifier.</returns>
        BsonDocument IdFor(Key partition) => new() { { CollectionField, collection }, { PartitionField, partition.ToString() } };
    }
}
