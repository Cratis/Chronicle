// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

internal sealed partial class ReleasableMongoCollection<TDocument>
{
    /// <inheritdoc/>
    public BulkWriteResult<TDocument> BulkWrite(IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().BulkWrite(requests, options, cancellationToken);

    /// <inheritdoc/>
    public BulkWriteResult<TDocument> BulkWrite(IClientSessionHandle session, IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().BulkWrite(session, requests, options, cancellationToken);

    /// <inheritdoc/>
    public Task<BulkWriteResult<TDocument>> BulkWriteAsync(IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().BulkWriteAsync(requests, options, cancellationToken);

    /// <inheritdoc/>
    public Task<BulkWriteResult<TDocument>> BulkWriteAsync(IClientSessionHandle session, IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().BulkWriteAsync(session, requests, options, cancellationToken);

    /// <inheritdoc/>
    public DeleteResult DeleteMany(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        Guarded().DeleteMany(filter, cancellationToken);

    /// <inheritdoc/>
    public DeleteResult DeleteMany(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DeleteMany(filter, options, cancellationToken);

    /// <inheritdoc/>
    public DeleteResult DeleteMany(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().DeleteMany(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteManyAsync(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        Guarded().DeleteManyAsync(filter, cancellationToken);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteManyAsync(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DeleteManyAsync(filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteManyAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().DeleteManyAsync(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public DeleteResult DeleteOne(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        Guarded().DeleteOne(filter, cancellationToken);

    /// <inheritdoc/>
    public DeleteResult DeleteOne(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DeleteOne(filter, options, cancellationToken);

    /// <inheritdoc/>
    public DeleteResult DeleteOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().DeleteOne(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOneAsync(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        Guarded().DeleteOneAsync(filter, cancellationToken);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOneAsync(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DeleteOneAsync(filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().DeleteOneAsync(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public TProjection FindOneAndDelete<TProjection>(FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndDelete(filter, options, cancellationToken);

    /// <inheritdoc/>
    public TProjection FindOneAndDelete<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndDelete(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndDeleteAsync<TProjection>(FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndDeleteAsync(filter, options, cancellationToken);

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndDeleteAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndDeleteAsync(session, filter, options, cancellationToken);

    /// <inheritdoc/>
    public TProjection FindOneAndReplace<TProjection>(FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndReplace(filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public TProjection FindOneAndReplace<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndReplace(session, filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndReplaceAsync<TProjection>(FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndReplaceAsync(filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndReplaceAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndReplaceAsync(session, filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public TProjection FindOneAndUpdate<TProjection>(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndUpdate(filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public TProjection FindOneAndUpdate<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndUpdate(session, filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndUpdateAsync<TProjection>(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndUpdateAsync(filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndUpdateAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().FindOneAndUpdateAsync(session, filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public void InsertOne(TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertOne(document, options, cancellationToken);

    /// <inheritdoc/>
    public void InsertOne(IClientSessionHandle session, TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertOne(session, document, options, cancellationToken);

    /// <inheritdoc/>
    public Task InsertOneAsync(TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertOneAsync(document, options, cancellationToken);

    /// <inheritdoc/>
    public Task InsertOneAsync(IClientSessionHandle session, TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertOneAsync(session, document, options, cancellationToken);

    /// <inheritdoc/>
    public void InsertMany(IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertMany(documents, options, cancellationToken);

    /// <inheritdoc/>
    public void InsertMany(IClientSessionHandle session, IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertMany(session, documents, options, cancellationToken);

    /// <inheritdoc/>
    public Task InsertManyAsync(IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertManyAsync(documents, options, cancellationToken);

    /// <inheritdoc/>
    public Task InsertManyAsync(IClientSessionHandle session, IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().InsertManyAsync(session, documents, options, cancellationToken);

    /// <inheritdoc/>
    public ReplaceOneResult ReplaceOne(FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOne(filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public ReplaceOneResult ReplaceOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOne(session, filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public Task<ReplaceOneResult> ReplaceOneAsync(FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOneAsync(filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public Task<ReplaceOneResult> ReplaceOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ReplaceOneAsync(session, filter, replacement, options, cancellationToken);

    /// <inheritdoc/>
    public UpdateResult UpdateMany(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateMany(filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public UpdateResult UpdateMany(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateMany(session, filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateManyAsync(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateManyAsync(filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateManyAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateManyAsync(session, filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public UpdateResult UpdateOne(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateOne(filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public UpdateResult UpdateOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateOne(session, filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOneAsync(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateOneAsync(filter, update, options, cancellationToken);

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().UpdateOneAsync(session, filter, update, options, cancellationToken);
}
