// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// A database handle that refuses operations after release without disposing the shared client.
/// </summary>
/// <param name="inner">The native database.</param>
/// <param name="release">The release state shared by this handle and its derivatives.</param>
internal sealed class ReleasableMongoDatabase(IMongoDatabase inner, MongoDatabaseRelease release) : IMongoDatabase
{
    /// <inheritdoc/>
    public IMongoClient Client
    {
        get
        {
            Release.ThrowIfReleased();
            throw new NotSupportedException("A releasable MongoDB database does not expose its shared client.");
        }
    }

    /// <inheritdoc/>
    public DatabaseNamespace DatabaseNamespace => inner.DatabaseNamespace;

    /// <inheritdoc/>
    public MongoDatabaseSettings Settings => inner.Settings;

    /// <summary>
    /// Gets the release state shared by this handle and its derivatives.
    /// </summary>
    internal MongoDatabaseRelease Release { get; } = release;

    /// <summary>
    /// Gets the shared client for provider internals, such as transaction setup and physical database identity.
    /// </summary>
    internal IMongoClient NativeClient => Guarded().Client;

    /// <inheritdoc/>
    public IAsyncCursor<TResult> Aggregate<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().Aggregate(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<TResult> Aggregate<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().Aggregate(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().AggregateAsync(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().AggregateAsync(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public void AggregateToCollection<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().AggregateToCollection(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public void AggregateToCollection<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().AggregateToCollection(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task AggregateToCollectionAsync<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().AggregateToCollectionAsync(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task AggregateToCollectionAsync<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().AggregateToCollectionAsync(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public void CreateCollection(string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateCollection(name, options, cancellationToken);

    /// <inheritdoc/>
    public void CreateCollection(IClientSessionHandle session, string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateCollection(session, name, options, cancellationToken);

    /// <inheritdoc/>
    public Task CreateCollectionAsync(string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateCollectionAsync(name, options, cancellationToken);

    /// <inheritdoc/>
    public Task CreateCollectionAsync(IClientSessionHandle session, string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateCollectionAsync(session, name, options, cancellationToken);

    /// <inheritdoc/>
    public void CreateView<TDocument, TResult>(string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateView(viewName, viewOn, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public void CreateView<TDocument, TResult>(IClientSessionHandle session, string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateView(session, viewName, viewOn, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task CreateViewAsync<TDocument, TResult>(string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateViewAsync(viewName, viewOn, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task CreateViewAsync<TDocument, TResult>(IClientSessionHandle session, string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Guarded().CreateViewAsync(session, viewName, viewOn, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public void DropCollection(string name, CancellationToken cancellationToken = default) =>
        Guarded().DropCollection(name, cancellationToken);

    /// <inheritdoc/>
    public void DropCollection(string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropCollection(name, options, cancellationToken);

    /// <inheritdoc/>
    public void DropCollection(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Guarded().DropCollection(session, name, cancellationToken);

    /// <inheritdoc/>
    public void DropCollection(IClientSessionHandle session, string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropCollection(session, name, options, cancellationToken);

    /// <inheritdoc/>
    public Task DropCollectionAsync(string name, CancellationToken cancellationToken = default) =>
        Guarded().DropCollectionAsync(name, cancellationToken);

    /// <inheritdoc/>
    public Task DropCollectionAsync(string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropCollectionAsync(name, options, cancellationToken);

    /// <inheritdoc/>
    public Task DropCollectionAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Guarded().DropCollectionAsync(session, name, cancellationToken);

    /// <inheritdoc/>
    public Task DropCollectionAsync(IClientSessionHandle session, string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Guarded().DropCollectionAsync(session, name, options, cancellationToken);

    /// <inheritdoc/>
    public IMongoCollection<TDocument> GetCollection<TDocument>(string name, MongoCollectionSettings? settings = null) =>
        new ReleasableMongoCollection<TDocument>(this, Guarded().GetCollection<TDocument>(name, settings));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListCollectionNames(ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollectionNames(options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<string> ListCollectionNames(IClientSessionHandle session, ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollectionNames(session, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListCollectionNamesAsync(ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollectionNamesAsync(options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListCollectionNamesAsync(IClientSessionHandle session, ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollectionNamesAsync(session, options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListCollections(ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollections(options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListCollections(IClientSessionHandle session, ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollections(session, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListCollectionsAsync(ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollectionsAsync(options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListCollectionsAsync(IClientSessionHandle session, ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().ListCollectionsAsync(session, options, cancellationToken);

    /// <inheritdoc/>
    public void RenameCollection(string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().RenameCollection(oldName, newName, options, cancellationToken);

    /// <inheritdoc/>
    public void RenameCollection(IClientSessionHandle session, string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().RenameCollection(session, oldName, newName, options, cancellationToken);

    /// <inheritdoc/>
    public Task RenameCollectionAsync(string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().RenameCollectionAsync(oldName, newName, options, cancellationToken);

    /// <inheritdoc/>
    public Task RenameCollectionAsync(IClientSessionHandle session, string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().RenameCollectionAsync(session, oldName, newName, options, cancellationToken);

    /// <inheritdoc/>
    public TResult RunCommand<TResult>(Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Guarded().RunCommand(command, readPreference, cancellationToken);

    /// <inheritdoc/>
    public TResult RunCommand<TResult>(IClientSessionHandle session, Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Guarded().RunCommand(session, command, readPreference, cancellationToken);

    /// <inheritdoc/>
    public Task<TResult> RunCommandAsync<TResult>(Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Guarded().RunCommandAsync(command, readPreference, cancellationToken);

    /// <inheritdoc/>
    public Task<TResult> RunCommandAsync<TResult>(IClientSessionHandle session, Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Guarded().RunCommandAsync(session, command, readPreference, cancellationToken);

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().Watch(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().Watch(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().WatchAsync(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Guarded().WatchAsync(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public IMongoDatabase WithReadConcern(ReadConcern readConcern) => new ReleasableMongoDatabase(Guarded().WithReadConcern(readConcern), Release);

    /// <inheritdoc/>
    public IMongoDatabase WithReadPreference(ReadPreference readPreference) => new ReleasableMongoDatabase(Guarded().WithReadPreference(readPreference), Release);

    /// <inheritdoc/>
    public IMongoDatabase WithWriteConcern(WriteConcern writeConcern) => new ReleasableMongoDatabase(Guarded().WithWriteConcern(writeConcern), Release);

    IMongoDatabase Guarded()
    {
        Release.ThrowIfReleased();
        return inner;
    }
}
