// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// MongoDB index operations bound to the originating database handle's lifetime.
/// </summary>
/// <typeparam name="TDocument">The document type.</typeparam>
/// <param name="inner">The native index manager.</param>
/// <param name="release">The originating database handle's release state.</param>
internal sealed class ReleasableMongoIndexes<TDocument>(IMongoIndexManager<TDocument> inner, MongoDatabaseRelease release) : IMongoIndexManager<TDocument>
{
    /// <inheritdoc/>
    public CollectionNamespace CollectionNamespace => inner.CollectionNamespace;

    /// <inheritdoc/>
    public IBsonSerializer<TDocument> DocumentSerializer => inner.DocumentSerializer;

    /// <inheritdoc/>
    public MongoCollectionSettings Settings => inner.Settings;

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        Guarded().CreateMany(models, cancellationToken);

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        Guarded().CreateMany(models, options, cancellationToken);

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        Guarded().CreateMany(session, models, cancellationToken);

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        Guarded().CreateMany(session, models, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        Guarded().CreateManyAsync(models, cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        Guarded().CreateManyAsync(models, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        Guarded().CreateManyAsync(session, models, cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        Guarded().CreateManyAsync(session, models, options, cancellationToken);

#pragma warning disable CS0618 // Forward the driver's obsolete overloads unchanged.
    /// <inheritdoc/>
    public string CreateOne(CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOne(model, options, cancellationToken);

    /// <inheritdoc/>
    public string CreateOne(IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOne(keys, options, cancellationToken);

    /// <inheritdoc/>
    public string CreateOne(IClientSessionHandle session, CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOne(session, model, options, cancellationToken);

    /// <inheritdoc/>
    public string CreateOne(IClientSessionHandle session, IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOne(session, keys, options, cancellationToken);

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOneAsync(model, options, cancellationToken);

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOneAsync(keys, options, cancellationToken);

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(IClientSessionHandle session, CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOneAsync(session, model, options, cancellationToken);

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(IClientSessionHandle session, IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateOneAsync(session, keys, options, cancellationToken);

#pragma warning restore CS0618

    /// <inheritdoc/>
    public void DropAll(CancellationToken cancellationToken = default) =>
        Guarded().DropAll(cancellationToken);

    /// <inheritdoc/>
    public void DropAll(DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropAll(options, cancellationToken);

    /// <inheritdoc/>
    public void DropAll(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        Guarded().DropAll(session, cancellationToken);

    /// <inheritdoc/>
    public void DropAll(IClientSessionHandle session, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropAll(session, options, cancellationToken);

    /// <inheritdoc/>
    public Task DropAllAsync(CancellationToken cancellationToken = default) =>
        Guarded().DropAllAsync(cancellationToken);

    /// <inheritdoc/>
    public Task DropAllAsync(DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropAllAsync(options, cancellationToken);

    /// <inheritdoc/>
    public Task DropAllAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        Guarded().DropAllAsync(session, cancellationToken);

    /// <inheritdoc/>
    public Task DropAllAsync(IClientSessionHandle session, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropAllAsync(session, options, cancellationToken);

    /// <inheritdoc/>
    public void DropOne(string name, CancellationToken cancellationToken = default) =>
        Guarded().DropOne(name, cancellationToken);

    /// <inheritdoc/>
    public void DropOne(string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropOne(name, options, cancellationToken);

    /// <inheritdoc/>
    public void DropOne(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Guarded().DropOne(session, name, cancellationToken);

    /// <inheritdoc/>
    public void DropOne(IClientSessionHandle session, string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropOne(session, name, options, cancellationToken);

    /// <inheritdoc/>
    public Task DropOneAsync(string name, CancellationToken cancellationToken = default) =>
        Guarded().DropOneAsync(name, cancellationToken);

    /// <inheritdoc/>
    public Task DropOneAsync(string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropOneAsync(name, options, cancellationToken);

    /// <inheritdoc/>
    public Task DropOneAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Guarded().DropOneAsync(session, name, cancellationToken);

    /// <inheritdoc/>
    public Task DropOneAsync(IClientSessionHandle session, string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropOneAsync(session, name, options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(CancellationToken cancellationToken = default) =>
        Guarded().List(cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(ListIndexesOptions options, CancellationToken cancellationToken = default) =>
        Guarded().List(options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        Guarded().List(session, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(IClientSessionHandle session, ListIndexesOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().List(session, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(CancellationToken cancellationToken = default) =>
        Guarded().ListAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(ListIndexesOptions options, CancellationToken cancellationToken = default) =>
        Guarded().ListAsync(options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        Guarded().ListAsync(session, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(IClientSessionHandle session, ListIndexesOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListAsync(session, options, cancellationToken);

    IMongoIndexManager<TDocument> Guarded()
    {
        release.ThrowIfReleased();
        return inner;
    }
}
