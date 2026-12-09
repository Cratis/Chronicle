// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

internal partial class ReleasableMongoCollection<TDocument>
{
    /// <inheritdoc/>
    public BulkWriteResult<TDocument> BulkWrite(IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (requests, options, cancellationToken), static (i, s) => i.BulkWrite(s.requests, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public BulkWriteResult<TDocument> BulkWrite(IClientSessionHandle session, IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, requests, options, cancellationToken), static (i, s) => i.BulkWrite(s.session, s.requests, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<BulkWriteResult<TDocument>> BulkWriteAsync(IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (requests, options, cancellationToken), static (i, s) => i.BulkWriteAsync(s.requests, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<BulkWriteResult<TDocument>> BulkWriteAsync(IClientSessionHandle session, IEnumerable<WriteModel<TDocument>> requests, BulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, requests, options, cancellationToken), static (i, s) => i.BulkWriteAsync(s.session, s.requests, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public DeleteResult DeleteMany(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, cancellationToken), static (i, s) => i.DeleteMany(s.filter, s.cancellationToken));

    /// <inheritdoc/>
    public DeleteResult DeleteMany(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, options, cancellationToken), static (i, s) => i.DeleteMany(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public DeleteResult DeleteMany(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, options, cancellationToken), static (i, s) => i.DeleteMany(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteManyAsync(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, cancellationToken), static (i, s) => i.DeleteManyAsync(s.filter, s.cancellationToken));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteManyAsync(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, options, cancellationToken), static (i, s) => i.DeleteManyAsync(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteManyAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, options, cancellationToken), static (i, s) => i.DeleteManyAsync(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public DeleteResult DeleteOne(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, cancellationToken), static (i, s) => i.DeleteOne(s.filter, s.cancellationToken));

    /// <inheritdoc/>
    public DeleteResult DeleteOne(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, options, cancellationToken), static (i, s) => i.DeleteOne(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public DeleteResult DeleteOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, options, cancellationToken), static (i, s) => i.DeleteOne(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOneAsync(FilterDefinition<TDocument> filter, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, cancellationToken), static (i, s) => i.DeleteOneAsync(s.filter, s.cancellationToken));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOneAsync(FilterDefinition<TDocument> filter, DeleteOptions options, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, options, cancellationToken), static (i, s) => i.DeleteOneAsync(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<DeleteResult> DeleteOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, DeleteOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, options, cancellationToken), static (i, s) => i.DeleteOneAsync(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TProjection FindOneAndDelete<TProjection>(FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, options, cancellationToken), static (i, s) => i.FindOneAndDelete(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TProjection FindOneAndDelete<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, options, cancellationToken), static (i, s) => i.FindOneAndDelete(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndDeleteAsync<TProjection>(FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, options, cancellationToken), static (i, s) => i.FindOneAndDeleteAsync(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndDeleteAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, FindOneAndDeleteOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, options, cancellationToken), static (i, s) => i.FindOneAndDeleteAsync(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TProjection FindOneAndReplace<TProjection>(FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, replacement, options, cancellationToken), static (i, s) => i.FindOneAndReplace(s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TProjection FindOneAndReplace<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, replacement, options, cancellationToken), static (i, s) => i.FindOneAndReplace(s.session, s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndReplaceAsync<TProjection>(FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, replacement, options, cancellationToken), static (i, s) => i.FindOneAndReplaceAsync(s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndReplaceAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, FindOneAndReplaceOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, replacement, options, cancellationToken), static (i, s) => i.FindOneAndReplaceAsync(s.session, s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TProjection FindOneAndUpdate<TProjection>(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, update, options, cancellationToken), static (i, s) => i.FindOneAndUpdate(s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TProjection FindOneAndUpdate<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, update, options, cancellationToken), static (i, s) => i.FindOneAndUpdate(s.session, s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndUpdateAsync<TProjection>(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, update, options, cancellationToken), static (i, s) => i.FindOneAndUpdateAsync(s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TProjection> FindOneAndUpdateAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, FindOneAndUpdateOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, update, options, cancellationToken), static (i, s) => i.FindOneAndUpdateAsync(s.session, s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void InsertOne(TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunVoid(inner, (document, options, cancellationToken), static (i, s) => i.InsertOne(s.document, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void InsertOne(IClientSessionHandle session, TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunVoid(inner, (session, document, options, cancellationToken), static (i, s) => i.InsertOne(s.session, s.document, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task InsertOneAsync(TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunTask(inner, (document, options, cancellationToken), static (i, s) => i.InsertOneAsync(s.document, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task InsertOneAsync(IClientSessionHandle session, TDocument document, InsertOneOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunTask(inner, (session, document, options, cancellationToken), static (i, s) => i.InsertOneAsync(s.session, s.document, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void InsertMany(IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunVoid(inner, (documents, options, cancellationToken), static (i, s) => i.InsertMany(s.documents, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void InsertMany(IClientSessionHandle session, IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunVoid(inner, (session, documents, options, cancellationToken), static (i, s) => i.InsertMany(s.session, s.documents, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task InsertManyAsync(IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunTask(inner, (documents, options, cancellationToken), static (i, s) => i.InsertManyAsync(s.documents, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task InsertManyAsync(IClientSessionHandle session, IEnumerable<TDocument> documents, InsertManyOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunTask(inner, (session, documents, options, cancellationToken), static (i, s) => i.InsertManyAsync(s.session, s.documents, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public ReplaceOneResult ReplaceOne(FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, replacement, options, cancellationToken), static (i, s) => i.ReplaceOne(s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public ReplaceOneResult ReplaceOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, replacement, options, cancellationToken), static (i, s) => i.ReplaceOne(s.session, s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<ReplaceOneResult> ReplaceOneAsync(FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, replacement, options, cancellationToken), static (i, s) => i.ReplaceOneAsync(s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<ReplaceOneResult> ReplaceOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, TDocument replacement, ReplaceOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, replacement, options, cancellationToken), static (i, s) => i.ReplaceOneAsync(s.session, s.filter, s.replacement, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public UpdateResult UpdateMany(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, update, options, cancellationToken), static (i, s) => i.UpdateMany(s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public UpdateResult UpdateMany(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, update, options, cancellationToken), static (i, s) => i.UpdateMany(s.session, s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateManyAsync(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, update, options, cancellationToken), static (i, s) => i.UpdateManyAsync(s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateManyAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, update, options, cancellationToken), static (i, s) => i.UpdateManyAsync(s.session, s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public UpdateResult UpdateOne(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, update, options, cancellationToken), static (i, s) => i.UpdateOne(s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public UpdateResult UpdateOne(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, update, options, cancellationToken), static (i, s) => i.UpdateOne(s.session, s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOneAsync(FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, update, options, cancellationToken), static (i, s) => i.UpdateOneAsync(s.filter, s.update, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<UpdateResult> UpdateOneAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, UpdateDefinition<TDocument> update, UpdateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, update, options, cancellationToken), static (i, s) => i.UpdateOneAsync(s.session, s.filter, s.update, s.options, s.cancellationToken));
}
