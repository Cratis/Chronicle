// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Patterns;
using Cratis.Chronicle.Storage.Patterns;
using MongoDB.Driver;
using KernelBehaviorPattern = Cratis.Chronicle.Concepts.Patterns.BehaviorPattern;

namespace Cratis.Chronicle.Storage.MongoDB.Patterns;

/// <summary>
/// Represents a MongoDB implementation of <see cref="IBehaviorPatternStorage"/>.
/// </summary>
/// <param name="database">The <see cref="IEventStoreNamespaceDatabase"/> the patterns are held in.</param>
public class BehaviorPatternStorage(IEventStoreNamespaceDatabase database) : IBehaviorPatternStorage
{
    readonly IMongoCollection<BehaviorPattern> _collection = database.GetCollection<BehaviorPattern>(WellKnownCollectionNames.BehaviorPatterns);
    readonly ConcurrentDictionary<string, byte> _ensuredIndexes = new();

    /// <summary>
    /// Gets the behavior pattern indexes.
    /// </summary>
    public static IReadOnlyList<CreateIndexModel<BehaviorPattern>> Indexes { get; } =
    [
        new(
            Builders<BehaviorPattern>.IndexKeys.Ascending(_ => _.GroupingKey).Ascending(_ => _.FacetSetKey),
            new CreateIndexOptions { Name = "scope-facet-set" })
    ];

    /// <inheritdoc/>
    public async Task Save(IEnumerable<KernelBehaviorPattern> patterns)
    {
        var writes = patterns
            .Select(pattern => pattern.ToMongoDB())
            .Select(document => new ReplaceOneModel<BehaviorPattern>(
                Builders<BehaviorPattern>.Filter.Eq(_ => _.Id, document.Id),
                document)
            {
                IsUpsert = true
            })
            .ToArray();

        if (writes.Length == 0)
        {
            return;
        }

        await EnsureIndexes();
        await _collection.BulkWriteAsync(writes);
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<KernelBehaviorPattern>> GetForScope(PatternGroupingKey groupingKey)
    {
        await EnsureIndexes();
        using var cursor = await _collection.FindAsync(Builders<BehaviorPattern>.Filter.Eq(_ => _.GroupingKey, groupingKey));
        var patterns = await cursor.ToListAsync();
        return [.. patterns.Select(pattern => pattern.ToKernel())];
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<KernelBehaviorPattern>> GetMatching(PatternGroupingKey groupingKey, IEnumerable<FacetSetKey> candidates)
    {
        var keys = candidates.Distinct().ToArray();
        if (keys.Length == 0)
        {
            return [];
        }

        var filter = Builders<BehaviorPattern>.Filter.And(
            Builders<BehaviorPattern>.Filter.Eq(_ => _.GroupingKey, groupingKey),
            Builders<BehaviorPattern>.Filter.In(_ => _.FacetSetKey, keys));

        await EnsureIndexes();
        using var cursor = await _collection.FindAsync(filter);
        var patterns = await cursor.ToListAsync();
        return [.. patterns.Select(pattern => pattern.ToKernel())];
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<PatternGroupingKey>> GetScopes()
    {
        await EnsureIndexes();
        using var cursor = await _collection.DistinctAsync(_ => _.GroupingKey, FilterDefinition<BehaviorPattern>.Empty);
        return await cursor.ToListAsync();
    }

    /// <inheritdoc/>
    public async Task RemoveAllExcept(PatternGroupingKey groupingKey, IEnumerable<FacetSetKey> surviving)
    {
        var filter = Builders<BehaviorPattern>.Filter.And(
            Builders<BehaviorPattern>.Filter.Eq(_ => _.GroupingKey, groupingKey),
            Builders<BehaviorPattern>.Filter.Nin(_ => _.FacetSetKey, surviving.Distinct()));

        await EnsureIndexes();
        await _collection.DeleteManyAsync(filter);
    }

    Task EnsureIndexes() => _collection.EnsureIndexesOnceAsync(_ensuredIndexes, Indexes.ToArray());
}
