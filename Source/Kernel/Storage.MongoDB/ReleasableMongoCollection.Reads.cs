// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

internal partial class ReleasableMongoCollection<TDocument>
{
    /// <inheritdoc/>
    public IAsyncCursor<TResult> Aggregate<TResult>(PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (pipeline, options, cancellationToken), static (i, s) => i.Aggregate(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TResult> Aggregate<TResult>(IClientSessionHandle session, PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.Aggregate(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (pipeline, options, cancellationToken), static (i, s) => i.AggregateAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(IClientSessionHandle session, PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.AggregateAsync(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void AggregateToCollection<TResult>(PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunVoid(inner, (pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollection(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void AggregateToCollection<TResult>(IClientSessionHandle session, PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunVoid(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollection(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task AggregateToCollectionAsync<TResult>(PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunTask(inner, (pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollectionAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task AggregateToCollectionAsync<TResult>(IClientSessionHandle session, PipelineDefinition<TDocument, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunTask(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollectionAsync(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public long CountDocuments(FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, options, cancellationToken), static (i, s) => i.CountDocuments(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public long CountDocuments(IClientSessionHandle session, FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, options, cancellationToken), static (i, s) => i.CountDocuments(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<long> CountDocumentsAsync(FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, options, cancellationToken), static (i, s) => i.CountDocumentsAsync(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<long> CountDocumentsAsync(IClientSessionHandle session, FilterDefinition<TDocument> filter, CountOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, options, cancellationToken), static (i, s) => i.CountDocumentsAsync(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TField> Distinct<TField>(FieldDefinition<TDocument, TField> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (field, filter, options, cancellationToken), static (i, s) => i.Distinct(s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TField> Distinct<TField>(IClientSessionHandle session, FieldDefinition<TDocument, TField> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, field, filter, options, cancellationToken), static (i, s) => i.Distinct(s.session, s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TField>> DistinctAsync<TField>(FieldDefinition<TDocument, TField> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (field, filter, options, cancellationToken), static (i, s) => i.DistinctAsync(s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TField>> DistinctAsync<TField>(IClientSessionHandle session, FieldDefinition<TDocument, TField> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, field, filter, options, cancellationToken), static (i, s) => i.DistinctAsync(s.session, s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TItem> DistinctMany<TItem>(FieldDefinition<TDocument, IEnumerable<TItem>> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (field, filter, options, cancellationToken), static (i, s) => i.DistinctMany(s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TItem> DistinctMany<TItem>(IClientSessionHandle session, FieldDefinition<TDocument, IEnumerable<TItem>> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, field, filter, options, cancellationToken), static (i, s) => i.DistinctMany(s.session, s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TItem>> DistinctManyAsync<TItem>(FieldDefinition<TDocument, IEnumerable<TItem>> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (field, filter, options, cancellationToken), static (i, s) => i.DistinctManyAsync(s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TItem>> DistinctManyAsync<TItem>(IClientSessionHandle session, FieldDefinition<TDocument, IEnumerable<TItem>> field, FilterDefinition<TDocument> filter, DistinctOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, field, filter, options, cancellationToken), static (i, s) => i.DistinctManyAsync(s.session, s.field, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public long EstimatedDocumentCount(EstimatedDocumentCountOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (options, cancellationToken), static (i, s) => i.EstimatedDocumentCount(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<long> EstimatedDocumentCountAsync(EstimatedDocumentCountOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.EstimatedDocumentCountAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TProjection> FindSync<TProjection>(FilterDefinition<TDocument> filter, FindOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (filter, options, cancellationToken), static (i, s) => i.FindSync(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TProjection> FindSync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, FindOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, filter, options, cancellationToken), static (i, s) => i.FindSync(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TProjection>> FindAsync<TProjection>(FilterDefinition<TDocument> filter, FindOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (filter, options, cancellationToken), static (i, s) => i.FindAsync(s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TProjection>> FindAsync<TProjection>(IClientSessionHandle session, FilterDefinition<TDocument> filter, FindOptions<TDocument, TProjection>? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, filter, options, cancellationToken), static (i, s) => i.FindAsync(s.session, s.filter, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(PipelineDefinition<ChangeStreamDocument<TDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (pipeline, options, cancellationToken), static (i, s) => i.Watch(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<TDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.Run(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.Watch(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(PipelineDefinition<ChangeStreamDocument<TDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (pipeline, options, cancellationToken), static (i, s) => i.WatchAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<TDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        database.Release.RunAsync(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.WatchAsync(s.session, s.pipeline, s.options, s.cancellationToken));
}
