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
/// Represents the ledger of the last event sequence number a <see cref="SinkWriteMode.ExactlyOnce"/> write applied for each partition of a read model.
/// </summary>
/// <remarks>
/// <para>
/// A projection that collapses several event sources onto one document is delivered each partition's events in order, but the
/// partitions overtake each other when one fails and is retried, so the document's own watermark cannot say whether an event was
/// applied. This ledger can: one row per partition holds the last sequence number applied for it, and the row is written in the
/// same transaction as the document, so either both reflect an event or neither does.
/// </para>
/// <para>
/// A row belongs to the read model, not to a collection, so it follows the read model through a replay promotion. A replay and
/// the removal of the read model clear its rows.
/// </para>
/// </remarks>
/// <param name="database">The database that holds the read model and the ledger.</param>
public sealed class AppliedLedger(IMongoDatabase database)
{
    const string ReadModelField = "rm";
    const string SequenceNumberField = "s";

    IMongoCollection<BsonDocument> Rows => database.GetCollection<BsonDocument>(SinkProvenanceNames.AppliedLedger);

    /// <summary>
    /// Records that a partition's event was applied, unless the ledger already holds that event or a later one.
    /// </summary>
    /// <param name="session">The session whose transaction also writes the document.</param>
    /// <param name="readModel">The read model written.</param>
    /// <param name="partition">The partition the event belongs to.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event.</param>
    /// <param name="write">Writes the document; only called when the event has not been applied.</param>
    /// <returns><see langword="true"/> when the event was applied; <see langword="false"/> when the ledger already held it.</returns>
    public async Task<bool> ApplyOnce(IClientSessionHandle session, ReadModelIdentifier readModel, Key partition, EventSequenceNumber eventSequenceNumber, Func<Task> write)
    {
        var id = IdFor(readModel, partition);
        var filter = Builders<BsonDocument>.Filter.Eq("_id", id);
        var row = await Rows.Find(session, filter).FirstOrDefaultAsync();
        if (row is not null && row.TryGetValue(SequenceNumberField, out var applied) && applied.ToInt64() >= (long)eventSequenceNumber.Value)
        {
            return false;
        }

        await write();
        await Rows.UpdateOneAsync(
            session,
            filter,
            Builders<BsonDocument>.Update
                .Set(ReadModelField, readModel.Value)
                .Max(SequenceNumberField, (long)eventSequenceNumber.Value),
            new UpdateOptions { IsUpsert = true });
        return true;
    }

    /// <summary>
    /// Forgets everything applied to a read model, because its documents are being rebuilt or removed.
    /// </summary>
    /// <param name="readModel">The read model.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Clear(ReadModelIdentifier readModel) =>
        await Rows.DeleteManyAsync(Builders<BsonDocument>.Filter.Eq(ReadModelField, readModel.Value));

    static string IdFor(ReadModelIdentifier readModel, Key partition) => $"{readModel.Value}/{partition}";
}
