// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Bson.Serialization.Serializers;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents an unfenced <see cref="ISinkWrites"/> for a container that holds times of day as text.
/// </summary>
/// <remarks>
/// Every update and replacement bypasses the validator of the container and hints a reserved index, so the server refuses it
/// in a container that does not have that index. The options and write models it is given are changed in place: the sink
/// recognizes bulk models by reference, both for guarded upserts and when it resumes after a failure.
/// </remarks>
internal sealed class TextTimeSinkWrites : ISinkWrites
{
    readonly ConcurrentDictionary<string, BsonDocument[]> _joinIndexes = new(StringComparer.Ordinal);

    /// <inheritdoc/>
    public int? MaxBatchSize => null;

    /// <inheritdoc/>
    public bool IsInBatch => false;

    /// <inheritdoc/>
    public Task<T> InBatch<T>(Func<Task<T>> work) => work();

    /// <inheritdoc/>
    public void AfterCommit(Action change) => change();

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options) =>
        collection.UpdateOneAsync(filter, update, Prepare(options, TextTimeContainer.IndexName));

    /// <inheritdoc/>
    public async Task<UpdateResult> UpdateMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter, UpdateDefinition<BsonDocument> update, UpdateOptions options)
    {
        var field = FirstFieldOf(filter.Render(new RenderArgs<BsonDocument>(BsonDocumentSerializer.Instance, BsonSerializer.SerializerRegistry)));
        if (!_joinIndexes.TryGetValue(collection.CollectionNamespace.CollectionName, out var joinIndexes))
        {
            joinIndexes = (await ReadIndexes(collection)).JoinIndexes;
        }

        try
        {
            return await collection.UpdateManyAsync(filter, update, Prepare(options, HintFor(field, joinIndexes)));
        }
        catch (Exception exception) when (TimeFormatRefusal.IsMissingHint(exception))
        {
            var current = await ReadIndexes(collection);
            if (!current.HasContainerIndex)
            {
                throw;
            }

            return await collection.UpdateManyAsync(filter, update, Prepare(options, HintFor(field, current.JoinIndexes)));
        }
    }

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOne(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        collection.DeleteOneAsync(filter);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteMany(IMongoCollection<BsonDocument> collection, FilterDefinition<BsonDocument> filter) =>
        collection.DeleteManyAsync(filter);

    /// <inheritdoc/>
    public Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, CancellationToken cancellationToken) =>
        BulkWrite(collection, requests, null, cancellationToken);

    /// <inheritdoc/>
    public async Task BulkWrite(IMongoCollection<BsonDocument> collection, IReadOnlyList<WriteModel<BsonDocument>> requests, IReadOnlySet<WriteModel<BsonDocument>>? guardedUpserts, CancellationToken cancellationToken)
    {
        foreach (var request in requests)
        {
            HintContainerIndex(request);
        }

        var options = new BulkWriteOptions { BypassDocumentValidation = true };
        var remaining = requests.ToArray();
        while (remaining.Length > 0)
        {
            try
            {
                await collection.BulkWriteAsync(remaining, options, cancellationToken);
                return;
            }
            catch (MongoBulkWriteException<BsonDocument> exception) when (UnfencedSinkWrites.IsRejectedGuardedUpsert(exception, remaining, guardedUpserts))
            {
                remaining = remaining.Skip(exception.WriteErrors[0].Index + 1).ToArray();
            }
        }
    }

    /// <summary>
    /// Forgets which declared indexes exist, so the next update of many documents lists them again.
    /// </summary>
    internal void ForgetIndexes() => _joinIndexes.Clear();

    static UpdateOptions Prepare(UpdateOptions options, string hint)
    {
        options.Hint = hint;
        options.BypassDocumentValidation = true;
        return options;
    }

    static void HintContainerIndex(WriteModel<BsonDocument> request)
    {
        switch (request)
        {
            case UpdateOneModel<BsonDocument> update:
                update.Hint = TextTimeContainer.IndexName;
                break;
            case UpdateManyModel<BsonDocument> update:
                update.Hint = TextTimeContainer.IndexName;
                break;
            case ReplaceOneModel<BsonDocument> replace:
                replace.Hint = TextTimeContainer.IndexName;
                break;
            case DeleteOneModel<BsonDocument>:
            case DeleteManyModel<BsonDocument>:
                break;
            default:
                throw new WriteNotSupportedInTextTimeContainer(request.ModelType);
        }
    }

    /// <summary>
    /// Finds the index to hint for a join. The choice only affects how much is read: every qualifying index holds every document.
    /// </summary>
    /// <param name="field">The field the join filter names first.</param>
    /// <param name="joinIndexes">The indexes a join can use.</param>
    /// <returns>The name of the index.</returns>
    static string HintFor(string field, BsonDocument[] joinIndexes) =>
        joinIndexes
            .Where(index => index["key"].AsBsonDocument.GetElement(0).Name == field)
            .OrderBy(index => index["key"].AsBsonDocument.ElementCount)
            .ThenBy(index => index["name"].AsString, StringComparer.Ordinal)
            .Select(index => index["name"].AsString)
            .FirstOrDefault(TextTimeContainer.IndexName);

    static string FirstFieldOf(BsonDocument filter)
    {
        // A join filter names the joined property first, also when it is combined with other clauses.
        if (filter.ElementCount == 0)
        {
            return string.Empty;
        }

        var (name, value) = (filter.GetElement(0).Name, filter.GetElement(0).Value);
        if (string.Equals(name, "$and", StringComparison.Ordinal) || string.Equals(name, "$or", StringComparison.Ordinal))
        {
            return FirstFieldOf(value.AsBsonArray[0].AsBsonDocument);
        }

        if (value is BsonDocument condition && condition.TryGetValue("$elemMatch", out var element))
        {
            var child = FirstFieldOf(element.AsBsonDocument);
            return child.StartsWith('$') ? name : $"{name}.{child}";
        }

        return name;
    }

    static BsonValue CollationOf(BsonDocument definition) => definition.GetValue("collation", new BsonDocument("locale", "simple"));

    static bool IsUsableForJoin(BsonDocument index, BsonValue collation) =>
        TextTimeContainer.IsDeclaredIndex(index) &&
        !index.GetValue("sparse", false).ToBoolean() &&
        !index.GetValue("hidden", false).ToBoolean() &&
        !index.Contains("partialFilterExpression") &&
        CollationOf(index).Equals(collation);

    static async Task<BsonValue> ReadCollectionCollation(IMongoCollection<BsonDocument> collection)
    {
        using var cursor = await collection.Database.ListCollectionsAsync(new ListCollectionsOptions
        {
            Filter = new BsonDocument("name", collection.CollectionNamespace.CollectionName)
        });
        var definitions = await cursor.ToListAsync();
        var options = definitions.FirstOrDefault()?.GetValue("options", new BsonDocument()).AsBsonDocument ?? new BsonDocument();
        return CollationOf(options);
    }

    async Task<(bool HasContainerIndex, BsonDocument[] JoinIndexes)> ReadIndexes(IMongoCollection<BsonDocument> collection)
    {
        using var cursor = await collection.Indexes.ListAsync();
        var indexes = await cursor.ToListAsync();
        var collation = await ReadCollectionCollation(collection);
        var hasContainerIndex = TextTimeContainer.HasContainerIndex(indexes);
        var joinIndexes = indexes.Where(index => IsUsableForJoin(index, collation)).ToArray();
        var name = collection.CollectionNamespace.CollectionName;

        // A listing without the container index is not kept: the container may be created or replaced later.
        if (hasContainerIndex)
        {
            _joinIndexes[name] = joinIndexes;
        }
        else
        {
            _joinIndexes.TryRemove(name, out _);
        }

        return (hasContainerIndex, joinIndexes);
    }
}
