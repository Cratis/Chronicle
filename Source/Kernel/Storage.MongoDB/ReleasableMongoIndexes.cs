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
        release.Run(inner, (models, cancellationToken), static (i, s) => i.CreateMany(s.models, s.cancellationToken));

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (models, options, cancellationToken), static (i, s) => i.CreateMany(s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, models, cancellationToken), static (i, s) => i.CreateMany(s.session, s.models, s.cancellationToken));

    /// <inheritdoc/>
    public IEnumerable<string> CreateMany(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, models, options, cancellationToken), static (i, s) => i.CreateMany(s.session, s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (models, cancellationToken), static (i, s) => i.CreateManyAsync(s.models, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (models, options, cancellationToken), static (i, s) => i.CreateManyAsync(s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, models, cancellationToken), static (i, s) => i.CreateManyAsync(s.session, s.models, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IEnumerable<string>> CreateManyAsync(IClientSessionHandle session, IEnumerable<CreateIndexModel<TDocument>> models, CreateManyIndexesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, models, options, cancellationToken), static (i, s) => i.CreateManyAsync(s.session, s.models, s.options, s.cancellationToken));

#pragma warning disable CS0618 // Forward the driver's obsolete overloads unchanged.
    /// <inheritdoc/>
    public string CreateOne(CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (model, options, cancellationToken), static (i, s) => i.CreateOne(s.model, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public string CreateOne(IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (keys, options, cancellationToken), static (i, s) => i.CreateOne(s.keys, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public string CreateOne(IClientSessionHandle session, CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, model, options, cancellationToken), static (i, s) => i.CreateOne(s.session, s.model, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public string CreateOne(IClientSessionHandle session, IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, keys, options, cancellationToken), static (i, s) => i.CreateOne(s.session, s.keys, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (model, options, cancellationToken), static (i, s) => i.CreateOneAsync(s.model, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (keys, options, cancellationToken), static (i, s) => i.CreateOneAsync(s.keys, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(IClientSessionHandle session, CreateIndexModel<TDocument> model, CreateOneIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, model, options, cancellationToken), static (i, s) => i.CreateOneAsync(s.session, s.model, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<string> CreateOneAsync(IClientSessionHandle session, IndexKeysDefinition<TDocument> keys, CreateIndexOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, keys, options, cancellationToken), static (i, s) => i.CreateOneAsync(s.session, s.keys, s.options, s.cancellationToken));

#pragma warning restore CS0618

    /// <inheritdoc/>
    public void DropAll(CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, cancellationToken, static (i, s) => i.DropAll(s));

    /// <inheritdoc/>
    public void DropAll(DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (options, cancellationToken), static (i, s) => i.DropAll(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropAll(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (session, cancellationToken), static (i, s) => i.DropAll(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public void DropAll(IClientSessionHandle session, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (session, options, cancellationToken), static (i, s) => i.DropAll(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropAllAsync(CancellationToken cancellationToken = default) =>
        release.RunTask(inner, cancellationToken, static (i, s) => i.DropAllAsync(s));

    /// <inheritdoc/>
    public Task DropAllAsync(DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (options, cancellationToken), static (i, s) => i.DropAllAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropAllAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (session, cancellationToken), static (i, s) => i.DropAllAsync(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropAllAsync(IClientSessionHandle session, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (session, options, cancellationToken), static (i, s) => i.DropAllAsync(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropOne(string name, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (name, cancellationToken), static (i, s) => i.DropOne(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public void DropOne(string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (name, options, cancellationToken), static (i, s) => i.DropOne(s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropOne(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (session, name, cancellationToken), static (i, s) => i.DropOne(s.session, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public void DropOne(IClientSessionHandle session, string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunVoid(inner, (session, name, options, cancellationToken), static (i, s) => i.DropOne(s.session, s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropOneAsync(string name, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (name, cancellationToken), static (i, s) => i.DropOneAsync(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropOneAsync(string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (name, options, cancellationToken), static (i, s) => i.DropOneAsync(s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropOneAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (session, name, cancellationToken), static (i, s) => i.DropOneAsync(s.session, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropOneAsync(IClientSessionHandle session, string name, DropIndexOptions options, CancellationToken cancellationToken = default) =>
        release.RunTask(inner, (session, name, options, cancellationToken), static (i, s) => i.DropOneAsync(s.session, s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(CancellationToken cancellationToken = default) =>
        release.Run(inner, cancellationToken, static (i, s) => i.List(s));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(ListIndexesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (options, cancellationToken), static (i, s) => i.List(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, cancellationToken), static (i, s) => i.List(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> List(IClientSessionHandle session, ListIndexesOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, options, cancellationToken), static (i, s) => i.List(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, cancellationToken, static (i, s) => i.ListAsync(s));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(ListIndexesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, cancellationToken), static (i, s) => i.ListAsync(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListAsync(IClientSessionHandle session, ListIndexesOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListAsync(s.session, s.options, s.cancellationToken));
}
