// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Storage.MongoDB.Generations.Gates;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Generations.Bindings;

/// <summary>
/// Initializes catalog collections before transactions.
/// </summary>
internal static class MaterializationBindingCollections
{
    /// <summary>
    /// The authoritative binding collection.
    /// </summary>
    internal const string Bindings = WellKnownCollectionNames.MaterializationBindings;

    /// <summary>
    /// The durable publication receipt collection.
    /// </summary>
    internal const string Receipts = WellKnownCollectionNames.MaterializationPublicationReceipts;

    static readonly string[] _catalog = [Bindings, Receipts, GenerationGateCollections.Gates];
    static readonly ListCollectionNamesOptions _catalogNames = new()
    {
        AuthorizedCollections = true,
        Filter = new BsonDocument("name", new BsonDocument("$in", new BsonArray(_catalog)))
    };
    static readonly ConditionalWeakTable<IMongoClient, ConcurrentDictionary<string, Lazy<Task>>> _ensured = new();
    static readonly Func<string, IMongoDatabase, Lazy<Task>> _newInitialization = static (_, database) => new(() => Create(database));

    /// <summary>
    /// Initializes the binding catalog if it has not been initialized or no longer exists.
    /// </summary>
    /// <param name="database">The database.</param>
    /// <returns>The collection initialization task.</returns>
    internal static async Task Ensure(IMongoDatabase database)
    {
        var cache = _ensured.GetValue(database.GetNativeClient(), static _ => new());
        var name = database.DatabaseNamespace.DatabaseName;
        var initialization = cache.GetOrAdd(name, _newInitialization, database);
        if (HasSucceeded(initialization) && !await CatalogExists(database))
        {
            // Do not evict a new initialization installed while this caller was probing.
            cache.TryRemove(KeyValuePair.Create(name, initialization));
            initialization = cache.GetOrAdd(name, _newInitialization, database);
        }
        else if (HasSucceeded(initialization) && cache.TryGetValue(name, out var current) && !ReferenceEquals(current, initialization))
        {
            // The probe found collections another caller just recreated: join that caller's pending initialization.
            initialization = current;
        }

        try
        {
            await initialization.Value;
        }
        catch
        {
            cache.TryRemove(KeyValuePair.Create(name, initialization));
            throw;
        }
    }

    static bool HasSucceeded(Lazy<Task> initialization) => initialization.IsValueCreated && initialization.Value.IsCompletedSuccessfully;

    static async Task<bool> CatalogExists(IMongoDatabase database)
    {
        using var collections = await database.ListCollectionNamesAsync(_catalogNames);
        return (await collections.ToListAsync()).Count == _catalog.Length;
    }

    static async Task Create(IMongoDatabase database)
    {
        foreach (var collection in _catalog)
        {
            try
            {
                await database.CreateCollectionAsync(collection);
            }
            catch (MongoCommandException error) when (error.Code == 48)
            {
                // Another initializer already created the collection.
            }
        }
        await database.GetCollection<BsonDocument>(Bindings).Indexes.CreateOneAsync(
            new CreateIndexModel<BsonDocument>(Builders<BsonDocument>.IndexKeys.Ascending("generations.destination")));
    }
}
