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
/// Represents the MongoDB collection holding the last event sequence number a <see cref="SinkWriteMode.ExactlyOnce"/> write applied for each partition of a read model.
/// </summary>
/// <remarks>
/// <para>
/// One row per partition, in the same database as the read model, written in the same transaction as the document.
/// The rule that decides whether an event is applied is <see cref="ExactlyOnceApplication"/>; this class only stores the positions.
/// </para>
/// <para>
/// A row belongs to the read model, not to a collection, so it follows the read model through a replay promotion. A replay and
/// the removal of the read model clear its rows, through an index on the read model so that does not scan other read models' rows.
/// </para>
/// </remarks>
/// <param name="database">The database that holds the read model and the ledger.</param>
public sealed class AppliedLedger(IMongoDatabase database)
{
    const string ReadModelField = "rm";
    const string SequenceNumberField = "s";

    IMongoCollection<BsonDocument> Rows => database.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger);

    /// <summary>
    /// Creates the index the ledger is cleared through. Safe to call again; a transaction cannot create it, so call it before one.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    public async Task EnsureIndexes() =>
        await Rows.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(
            Builders<BsonDocument>.IndexKeys.Ascending(ReadModelField),
            new CreateIndexOptions { Name = "rm" }));

    /// <summary>
    /// Gets the positions bound to a transaction, so that a recorded position commits with the document written in it.
    /// </summary>
    /// <param name="session">The session whose transaction also writes the document.</param>
    /// <param name="readModel">The read model the positions belong to.</param>
    /// <returns>The <see cref="IAppliedPositions"/>.</returns>
    public IAppliedPositions In(IClientSessionHandle session, ReadModelIdentifier readModel) => new Positions(Rows, session, readModel);

    /// <summary>
    /// Forgets everything applied to a read model, because its documents are being rebuilt or removed.
    /// </summary>
    /// <param name="readModel">The read model.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Clear(ReadModelIdentifier readModel) =>
        await Rows.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq(ReadModelField, readModel.Value));

    sealed class Positions(IMongoCollection<BsonDocument> rows, IClientSessionHandle session, ReadModelIdentifier readModel) : IAppliedPositions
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
                    .Set(ReadModelField, readModel.Value)
                    .Max(SequenceNumberField, (long)eventSequenceNumber.Value),
                new UpdateOptions { IsUpsert = true });

        string IdFor(Key partition) => $"{readModel.Value}/{partition}";
    }
}
