// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;
using MongoDB.Driver.Search;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// A collection bound to the lifetime of the database handle that opened it.
/// </summary>
/// <typeparam name="TDocument">The document type.</typeparam>
/// <param name="database">The database handle.</param>
/// <param name="inner">The native collection.</param>
internal partial class ReleasableMongoCollection<TDocument>(ReleasableMongoDatabase database, IMongoCollection<TDocument> inner) : IMongoCollection<TDocument>
{
    /// <inheritdoc/>
    public CollectionNamespace CollectionNamespace => inner.CollectionNamespace;

    /// <inheritdoc/>
    public IMongoDatabase Database => database;

    /// <inheritdoc/>
    public IBsonSerializer<TDocument> DocumentSerializer => inner.DocumentSerializer;

    /// <inheritdoc/>
    public IMongoIndexManager<TDocument> Indexes => new ReleasableMongoIndexes<TDocument>(Guarded().Indexes, database.Release);

    /// <inheritdoc/>
    public IMongoSearchIndexManager SearchIndexes => new ReleasableMongoSearchIndexes(Guarded().SearchIndexes, database.Release);

    /// <inheritdoc/>
    public MongoCollectionSettings Settings => inner.Settings;

    /// <inheritdoc/>
    public IFilteredMongoCollection<TDerivedDocument> OfType<TDerivedDocument>()
        where TDerivedDocument : TDocument => new ReleasableFilteredMongoCollection<TDerivedDocument>(database, Guarded().OfType<TDerivedDocument>());

    /// <inheritdoc/>
    public IMongoCollection<TDocument> WithReadConcern(ReadConcern readConcern) => new ReleasableMongoCollection<TDocument>(database, Guarded().WithReadConcern(readConcern));

    /// <inheritdoc/>
    public IMongoCollection<TDocument> WithReadPreference(ReadPreference readPreference) => new ReleasableMongoCollection<TDocument>(database, Guarded().WithReadPreference(readPreference));

    /// <inheritdoc/>
    public IMongoCollection<TDocument> WithWriteConcern(WriteConcern writeConcern) => new ReleasableMongoCollection<TDocument>(database, Guarded().WithWriteConcern(writeConcern));

#pragma warning disable CS0618 // Forward the driver's obsolete members unchanged.
    /// <inheritdoc/>
    public long Count(FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().Count(filter, options, cancellationToken);

    /// <inheritdoc/>
    public long Count(IClientSessionHandle session, FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().Count(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<long> CountAsync(FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CountAsync(filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<long> CountAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CountAsync(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task InsertOneAsync(TDocument document, CancellationToken _cancellationToken) =>
        Guarded().InsertOneAsync(document, _cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<TResult> MapReduce<TResult>(BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<TDocument, TResult>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().MapReduce(map, reduce, options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<TResult> MapReduce<TResult>(IClientSessionHandle session, BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<TDocument, TResult>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().MapReduce(session, map, reduce, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> MapReduceAsync<TResult>(BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<TDocument, TResult>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().MapReduceAsync(map, reduce, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> MapReduceAsync<TResult>(IClientSessionHandle session, BsonJavaScript map, BsonJavaScript reduce, MapReduceOptions<TDocument, TResult>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().MapReduceAsync(session, map, reduce, options, cancellationToken);

    /// <inheritdoc/>
    public ReplaceOneResult ReplaceOne(FilterDefinition<TDocument> filter, TDocument replacement, UpdateOptions options, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOne(filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public ReplaceOneResult ReplaceOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, UpdateOptions options, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOne(session, filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public Task<ReplaceOneResult> ReplaceOneAsync(FilterDefinition<TDocument> filter, TDocument replacement, UpdateOptions options, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOneAsync(filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public Task<ReplaceOneResult> ReplaceOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, UpdateOptions options, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOneAsync(session, filter, replacement, options, cancellationToken);
#pragma warning restore CS0618

    IMongoCollection<TDocument> Guarded()
    {
        database.Release.ThrowIfReleased();
        return inner;
    }
}
