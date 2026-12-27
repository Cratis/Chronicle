// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Monads;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

public partial class Sink
{
    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValueInRoot(PropertyPath childPropertyPath, object childValue, Key rootKey)
    {
        var timeMode = await CaptureMode();
        await SettleGuardedBulkReads();
        var rootId = ConvertScopedRootKey(rootKey, timeMode);
        TrackDocumentRead(SinkCacheKey.For(rootId));

        if (_isBulkMode && TryAnswerFromScopedBulk(SinkCacheKey.For(rootId), out var state))
        {
            return FindScopedRootInBulkState(childPropertyPath, childValue, rootKey, state, timeMode);
        }

        var collection = Collection;
        var filter = Builders<BsonDocument>.Filter.Eq("_id", rootId) &
            ChildIdentifierFilter.MatchingInRoot(childPropertyPath.ToMongoDB(), childValue, timeMode.Converter, childPropertyPath);
        using var result = await collection.FindAsync(
            filter,
            new FindOptions<BsonDocument>
            {
                Projection = Builders<BsonDocument>.Projection.Include("_id"),
                Limit = 1
            });
        var document = await result.FirstOrDefaultAsync();
        if (document is null || !document.TryGetValue("_id", out var id)) return Option<Key>.None();
        return new Option<Key>(KeyFromStoredId(id, timeMode));
    }

    Option<Key> FindScopedRootInBulkState(PropertyPath childPropertyPath, object childValue, Key rootKey, ExpandoObject? state, SinkTimeMode timeMode)
    {
        if (state is null || !BulkStateValueMatch.TryFindValueInDocument(state, childPropertyPath.Segments.ToArray(), 0, childValue, timeMode.Format)) return Option<Key>.None();
        var cacheKey = SinkCacheKey.For(ConvertScopedRootKey(rootKey, timeMode));
        return new Option<Key>(_bulkKeysByCacheKey.GetValueOrDefault(cacheKey, rootKey));
    }

    bool TryAnswerFromScopedBulk(string cacheKey, out ExpandoObject? answer)
    {
        if (_bulkStateCache.TryGetValue(cacheKey, out var cachedState))
        {
            answer = cachedState;
            return true;
        }

        answer = default;
        return _bulkPendingDeletes.ContainsKey(cacheKey) || _pagePrefetch.IsKnownMiss(cacheKey);
    }

    BsonValue ConvertScopedRootKey(Key rootKey, SinkTimeMode timeMode)
    {
        var id = rootKey.Value?.ToString();
        return id is not null && HasGuidRootSchema() && !Guid.TryParse(id, out _)
            ? new BsonString(id)
            : timeMode.Converter.ToBsonValue(rootKey);
    }

    bool HasGuidRootSchema()
    {
        var schema = readModel.GetSchemaForLatestGeneration();
        var keyPropertyName = schema.HasKeyProperty() ? schema.GetKeyProperty().Name : schema.GetLikelyKeyPropertyName();
        if (string.IsNullOrEmpty(keyPropertyName)) return false;
        var format = schema.GetSchemaPropertyForPropertyPath(keyPropertyName)?.Format?.TrimEnd('?').ToLowerInvariant();
        return string.Equals(format, "guid", StringComparison.Ordinal) || string.Equals(format, "uuid", StringComparison.Ordinal);
    }
}
