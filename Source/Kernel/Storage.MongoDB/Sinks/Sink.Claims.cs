// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <content>
/// Atomic claims on keyed read model writes.
/// </content>
public partial class Sink
{
    const int MaxClaims = 5000;
    const int ClaimAttempts = 3;
    const int ReleaseChunkSize = 500;
    const string ClaimFailureReason = "MongoDB could not complete the claimed read model write.";

    static readonly string _claimCapacityPath = $"{WellKnownProperties.Claims}.{MaxClaims - 1}";

    int _claimCapacityLogged;

    bool ReservesClaimField => MongoSinkClaimField.IsReserved(readModel.GetSchemaForLatestGeneration());

    /// <inheritdoc/>
    public async Task<SinkClaimResult> ApplyChangesWithClaim(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode,
        SinkWriteClaim claim,
        bool immediately = false)
    {
        try
        {
            _bulkCancellation.Token.ThrowIfCancellationRequested();
            if (!CanClaim(key, changeset, mode))
            {
                var writeResult = immediately
                    ? await ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)
                    : await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);
                return new(RedactClaimFailures(writeResult), SinkClaimOutcome.NotStored);
            }

            var drained = _isBulkMode ? new HashSet<BulkBatch>((await DrainBulk()).Batches) : null;
            var attempt = new ClaimAttempt(SinkClaims.Token(claim));
            var options = new SinkWriteOptions(mode, drained, Claim: attempt);
            var result = await ApplyClaim(key, changeset, eventSequenceNumber, options, attempt);
            if (result.Outcome == SinkClaimOutcome.NotStored && attempt.NeedsFallback)
            {
                if (Interlocked.Exchange(ref _claimCapacityLogged, 1) == 0)
                {
                    logger.ClaimCapacityReached(readModel.Identifier);
                }

                var fallback = immediately
                    ? await ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)
                    : await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);
                result = new(RedactClaimFailures(fallback), SinkClaimOutcome.NotStored);
            }

            if (drained is not null)
            {
                result = result with
                {
                    WriteResult = result.WriteResult with { FailedPartitions = TakeBulkFailures(drained).Select(RedactClaimFailure).Concat(result.WriteResult.FailedPartitions).ToArray() }
                };
            }

            return result;
        }
        catch (BulkWindowLost)
        {
            throw new BulkWindowLost();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException(ClaimFailureReason);
        }
    }

    /// <inheritdoc/>
    public async Task<bool> HasClaim(Key key, SinkWriteClaim claim)
    {
        try
        {
            if (!ReservesClaimField || (_isBulkMode && _bulkPendingDeletes.ContainsKey(SinkCacheKey.For(converter.ToBsonValue(key)))))
            {
                return false;
            }

            return await HoldsClaim(key, SinkClaims.Token(claim));
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException("MongoDB could not read the read model write claim.");
        }
    }

    /// <inheritdoc/>
    public async Task ReleaseClaims(IReadOnlyCollection<Key> keys, IReadOnlyCollection<SinkWriteClaim> claims)
    {
        if (keys.Count == 0 || claims.Count == 0 || !ReservesClaimField)
        {
            return;
        }

        try
        {
            var tokens = claims.Select(SinkClaims.Token).Distinct(StringComparer.Ordinal).ToArray();
            var filter = Builders<BsonDocument>.Filter;
            var update = Builders<BsonDocument>.Update.PullAll(WellKnownProperties.Claims, tokens);
            foreach (var chunk in keys.Chunk(ReleaseChunkSize))
            {
                await writes.UpdateMany(Collection, filter.And(filter.Or(chunk.Select(FilterForKey)), filter.AnyIn(WellKnownProperties.Claims, tokens)), update, new UpdateOptions());
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            throw new InvalidOperationException("MongoDB could not release the read model write claims.");
        }
    }

    static SinkWriteResult RedactClaimFailures(SinkWriteResult result) =>
        result with { FailedPartitions = result.FailedPartitions.Select(RedactClaimFailure).ToArray() };

    static FailedPartition RedactClaimFailure(FailedPartition failure) => failure with { Reason = ClaimFailureReason };

    static FailedPartition ClaimFailure(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber position, int code) =>
        new(PartitionFor(key, changeset), position) { Reason = $"MongoDB write error {code}." };

    static bool IsClaimSizeError(int code) => code is 10334 or 17419 or 17420;

    static bool IsDuplicateClaimId(MongoCommandException exception)
    {
        if (exception.Code != DuplicateKeyErrorCode)
        {
            return false;
        }

        if (exception.Result.TryGetValue("keyPattern", out var pattern) && pattern is BsonDocument fields)
        {
            return fields.ElementCount == 1 && fields.Contains("_id");
        }

        var message = exception.Result.GetValue("errmsg", BsonNull.Value);
        if (!message.IsString)
        {
            return false;
        }

        var keyDetails = message.AsString.IndexOf(" dup key:", StringComparison.Ordinal);
        return keyDetails >= 0 && message.AsString.AsSpan(0, keyDetails).EndsWith(" index: _id_", StringComparison.Ordinal);
    }

    static IEnumerable<string> ReadClaimTokens(BsonDocument? row) =>
        row is not null && row.TryGetValue(WellKnownProperties.Claims, out var stored) && stored is BsonArray tokens
            ? tokens.Where(token => token.IsString).Select(token => token.AsString)
            : [];

    static FilterDefinition<BsonDocument> WithoutClaim(FilterDefinition<BsonDocument> filter, string token) =>
        Builders<BsonDocument>.Filter.And(filter, new BsonDocument(WellKnownProperties.Claims, new BsonDocument("$ne", token)), Builders<BsonDocument>.Filter.Exists(_claimCapacityPath, false));

    bool CanClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteMode mode)
    {
        if (!SinkClaims.Supports(mode) || !ReservesClaimField || changeset.HasBeenRemoved())
        {
            return false;
        }

        var plan = PlanWrite(key, changeset);
        return !plan.UsesJoinTargetsOnlyFilter && !plan.ShouldSuppressRootUpdateAfterRootLevelJoin &&
            (!changeset.HasJoined() || (changesetConverter is ChangesetConverter && ChangesetConverter.CanClaimOrderedRun(changeset.Changes)));
    }

    async Task<SinkClaimResult> ApplyClaim(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber position, SinkWriteOptions options, ClaimAttempt attempt)
    {
        for (var retry = 0; retry < ClaimAttempts; retry++)
        {
            var duplicate = false;
            SinkWriteResult result;
            try
            {
                if ((changeset.HasJoined() || changeset.Changes.Any(change => change is ChildRemovedFromAll)) && await HoldsClaim(key, attempt.Token))
                {
                    writes.AfterCommit(() => EvictBulkState(key));
                    return new(SinkWriteResult.Applied([]), SinkClaimOutcome.AlreadyClaimed);
                }

                result = await ApplyChangesCore(key, changeset, position, options);
            }
            catch (MongoCommandException error) when (ReferenceEquals(attempt.CommandError, error) && IsClaimSizeError(error.Code))
            {
                attempt.NeedsFallback = true;
                writes.AfterCommit(() => EvictBulkState(key));
                return new(SinkWriteResult.Applied([]), SinkClaimOutcome.NotStored);
            }
            catch (MongoCommandException error) when (ReferenceEquals(attempt.CommandError, error) && IsDuplicateClaimId(error))
            {
                duplicate = true;
                result = SinkWriteResult.Applied([]);
            }
            catch (MongoCommandException error) when (ReferenceEquals(attempt.CommandError, error))
            {
                writes.AfterCommit(() => EvictBulkState(key));
                return new(SinkWriteResult.Applied([ClaimFailure(key, changeset, position, error.Code)]), SinkClaimOutcome.NotStored);
            }
            catch (MongoWriteException error) when (error.WriteError is not null && error.WriteConcernError is null)
            {
                writes.AfterCommit(() => EvictBulkState(key));
                return new(SinkWriteResult.Applied([ClaimFailure(key, changeset, position, error.WriteError.Code)]), SinkClaimOutcome.NotStored);
            }

            if (attempt.StoredRow is { } stored)
            {
                await RemoveStaleClaims(key, stored, attempt.Token);
                return new(SinkWriteResult.Applied(result.FailedPartitions), SinkClaimOutcome.Stored);
            }

            writes.AfterCommit(() => EvictBulkState(key));
            if (!attempt.NeedsClaimRead && !result.IsSuperseded)
            {
                return new(result, SinkClaimOutcome.NotStored);
            }

            var row = await ReadClaimState(key);
            var tokens = ReadClaimTokens(row).ToArray();
            if (tokens.Contains(attempt.Token, StringComparer.Ordinal))
            {
                return new(SinkWriteResult.Applied([]), SinkClaimOutcome.AlreadyClaimed);
            }

            if (row is not null && row.TryGetValue(WellKnownProperties.Claims, out var field) && field is BsonArray { Count: >= MaxClaims })
            {
                attempt.NeedsFallback = true;
                return new(result, SinkClaimOutcome.NotStored);
            }

            if (options.Mode == SinkWriteMode.OnlyWhenAdvancingWatermark && position.IsActualValue &&
                row is not null && row.TryGetValue(WellKnownProperties.LastHandledEventSequenceNumber, out var watermark) &&
                watermark.IsNumeric && watermark.ToInt64() >= (long)position.Value)
            {
                return new(SinkWriteResult.Superseded, SinkClaimOutcome.NotStored);
            }

            if (!duplicate)
            {
                return new(result, SinkClaimOutcome.NotStored);
            }
        }

        throw new InvalidOperationException(ClaimFailureReason);
    }

    async Task<UpdateResult> WriteClaim(UpdateWrite write, IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteOptions options, ClaimAttempt attempt)
    {
        var update = Builders<BsonDocument>.Update;
        attempt.NeedsClaimRead = true;
        try
        {
            attempt.StoredRow = await writes.FindOneAndUpdate(
                Collection,
                WithoutClaim(write.Filter, attempt.Token),
                update.Combine(write.Converted.UpdateDefinition, update.AddToSet(WellKnownProperties.Claims, attempt.Token)),
                new FindOneAndUpdateOptions<BsonDocument>
                {
                    IsUpsert = write.IsUpsert,
                    ArrayFilters = write.Converted.ArrayFilters,
                    ReturnDocument = ReturnDocument.After,
                    Projection = Builders<BsonDocument>.Projection.Include(WellKnownProperties.Claims).Exclude("_id")
                });
        }
        catch (MongoCommandException error)
        {
            attempt.CommandError = error;
            throw;
        }

        var matched = attempt.StoredRow is null ? 0L : 1L;
        var result = new UpdateResult.Acknowledged(matched, matched, null);
        if (matched > 0)
        {
            if (changeset.HasJoined() || changeset.CurrentState is null)
            {
                writes.AfterCommit(() => EvictBulkState(write.Key));
            }
            else
            {
                CacheImmediateWrite(write, changeset, options, result);
            }
        }
        return result;
    }

    async Task<bool> HoldsClaim(Key key, string token)
    {
        var filter = Builders<BsonDocument>.Filter;
        var row = await Collection.WithReadPreference(ReadPreference.Primary)
            .Find(filter.And(FilterForKey(key), filter.Eq(WellKnownProperties.Claims, token)))
            .Project(Builders<BsonDocument>.Projection.Include("_id"))
            .FirstOrDefaultAsync();
        return row is not null;
    }

    async Task<BsonDocument?> ReadClaimState(Key key) =>
        await Collection.WithReadPreference(ReadPreference.Primary)
            .Find(FilterForKey(key))
            .Project(Builders<BsonDocument>.Projection.Include(WellKnownProperties.Claims).Include(WellKnownProperties.LastHandledEventSequenceNumber))
            .FirstOrDefaultAsync();

    async Task RemoveStaleClaims(Key key, BsonDocument stored, string token)
    {
        try
        {
            var stale = SinkClaims.Stale(string.Concat(ReadClaimTokens(stored)), token).ToArray();
            if (stale.Length != 0)
            {
                await writes.UpdateOne(Collection, FilterForKey(key), Builders<BsonDocument>.Update.PullAll(WellKnownProperties.Claims, stale), new UpdateOptions());
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.ClaimCleanupFailed(readModel.Identifier);
        }
    }

    ExpandoObject? StripClaimState(ExpandoObject? state)
    {
        if (state is not IDictionary<string, object?> values || !values.ContainsKey(WellKnownProperties.Claims) || !ReservesClaimField)
        {
            return state;
        }

        var copy = new ExpandoObject();
        var filtered = (IDictionary<string, object?>)copy;
        foreach (var (name, value) in values)
        {
            if (!string.Equals(name, WellKnownProperties.Claims, StringComparison.Ordinal))
            {
                filtered.Add(name, value);
            }
        }

        return copy;
    }

    ExpandoObject ToState(BsonDocument document)
    {
        var schema = readModel.GetSchemaForLatestGeneration();
        if (document.Contains(WellKnownProperties.Claims) && ReservesClaimField)
        {
            document = new BsonDocument(document.Elements.Where(element => !string.Equals(element.Name, WellKnownProperties.Claims, StringComparison.Ordinal)));
        }

        return expandoObjectConverter.ToExpandoObject(document, schema);
    }

    sealed class ClaimAttempt(string token)
    {
        public string Token { get; } = token;

        public bool NeedsClaimRead { get; set; }

        public bool NeedsFallback { get; set; }

        public BsonDocument? StoredRow { get; set; }

        public MongoCommandException? CommandError { get; set; }

        public void Reset()
        {
            NeedsClaimRead = false;
            NeedsFallback = false;
            StoredRow = null;
            CommandError = null;
        }
    }
}
