// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// The <see cref="SinkWriteMode.ExactlyOnce"/> part of the <see cref="Sink"/>: a document several event sources write is updated together with a ledger of what was applied.
/// </content>
public partial class Sink
{
    static readonly TransactionOptions _exactlyOnceTransaction = new(ReadConcern.Snapshot, ReadPreference.Primary, WriteConcern.WMajority);

    Task<bool>? _supportsTransactions;
    Task? _ledgerIndexed;

    AppliedLedger Ledger => new(Collection.Database);

    /// <inheritdoc/>
    public Task<bool> CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite write) =>
        write == ExactlyOnceWrite.Document ? SupportsTransactions() : Task.FromResult(false);

    /// <summary>
    /// Writes a changeset exactly once: the document update and the record of the applied event commit in one transaction, and an
    /// event the ledger already holds for its partition is not written again.
    /// </summary>
    /// <param name="key">The key of the document.</param>
    /// <param name="changeset">The changeset to write.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event the changeset is for.</param>
    /// <param name="options">The options of the write.</param>
    /// <returns>The outcome; superseded when the event had been applied already.</returns>
    async Task<SinkWriteResult> ApplyExactlyOnce(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteOptions options)
    {
        var converted = await ConvertForExactlyOnce(key, changeset, eventSequenceNumber, options.TimeMode);
        if (!converted.hasChanges)
        {
            return SinkWriteResult.Applied([]);
        }

        var plan = PlanWrite(key, changeset, options.TimeMode);
        var write = new UpdateWrite(key, eventSequenceNumber, converted, plan.Filter, plan.IsUpsert);
        if (write.Key is FlatCompositeKey && write.IsUpsert)
        {
            write = write with
            {
                Converted = write.Converted with
                {
                    UpdateDefinition = Builders<BsonDocument>.Update.Combine(write.Converted.UpdateDefinition, Builders<BsonDocument>.Update.SetOnInsert("_id", options.TimeMode.Converter.ToBsonValue(write.Key)))
                }
            };
        }

        var partition = options.PartitionOr(key);
        var ledger = Ledger;
        var collection = Collection;
        using var session = await collection.Database.Client.StartSessionAsync();
        await EnsureLedgerIndexed(ledger);
        bool applied;
        try
        {
            applied = await session.WithTransactionAsync(
                async (transaction, _) => await ExactlyOnceApplication.ApplyOnce(
                    ledger.In(transaction, readModel.Identifier),
                    partition,
                    eventSequenceNumber,
                    () => collection.UpdateOneAsync(
                        transaction,
                        write.Filter,
                        write.Converted.UpdateDefinition,
                        options.TimeMode.Apply(new UpdateOptions { IsUpsert = write.IsUpsert, ArrayFilters = write.Converted.ArrayFilters }))),
                _exactlyOnceTransaction);
        }
        catch (Exception exception) when (TimeFormatRefusal.IsRefusal(exception))
        {
            // This write does not go through ISinkWrites, which is where refusals are otherwise observed.
            TimeModes?.Forget();
            throw;
        }

        // The document is read back from the collection from now on: nothing this window cached describes it any more.
        writes.AfterCommit(() => EvictBulkState(key, options.TimeMode));
        return applied ? SinkWriteResult.Applied([]) : SinkWriteResult.Superseded;
    }

    /// <summary>
    /// Decides how a write is made when the mode asks for exactly once: on a server that cannot commit transactions it is made as it always was.
    /// </summary>
    /// <param name="changeset">The changeset to write.</param>
    /// <param name="eventSequenceNumber">The sequence number of the event the changeset is for.</param>
    /// <param name="mode">The requested mode.</param>
    /// <returns>The mode to write with.</returns>
    async Task<SinkWriteMode> ResolveExactlyOnce(IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode)
    {
        if (mode != SinkWriteMode.ExactlyOnce)
        {
            return mode;
        }

        // Without a sequence number there is nothing to record, and a removal or a join is not a single document write.
        if (!eventSequenceNumber.IsActualValue || changeset.HasBeenRemoved() || changeset.HasJoined())
        {
            return SinkWriteMode.Always;
        }

        return await SupportsTransactions() ? SinkWriteMode.ExactlyOnce : SinkWriteMode.Always;
    }

    async Task EnsureLedgerIndexed(AppliedLedger ledger)
    {
        try
        {
            await (_ledgerIndexed ??= ledger.EnsureIndexes());
        }
        catch
        {
            _ledgerIndexed = null;
            throw;
        }
    }

    async Task<bool> SupportsTransactions()
    {
        // Remembered only once it has succeeded, so a failed probe is asked again and never displaces an answer another caller got.
        var probe = _supportsTransactions ?? ProbeTransactions();
        var supported = await probe;
        _supportsTransactions = probe;
        return supported;
    }

    async Task<bool> ProbeTransactions()
    {
        var supported = await MongoTopology.SupportsTransactionsOn(Collection.Database);
        if (!supported)
        {
            logger.ExactlyOnceNeedsTransactions(readModel.Identifier);
        }

        return supported;
    }

    async Task<UpdateDefinitionAndArrayFilters> ConvertForExactlyOnce(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkTimeMode timeMode)
    {
        DirectWritesFor(timeMode).BeforeWrite();
        return await timeMode.ChangesetConverter.ToUpdateDefinition(key, changeset, eventSequenceNumber);
    }
}
