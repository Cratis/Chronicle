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
    public IMongoClient Client => new ReleasableMongoClient(NativeClient, Release);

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
        Release.Run(inner, (pipeline, options, cancellationToken), static (i, s) => i.Aggregate(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<TResult> Aggregate<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.Aggregate(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (pipeline, options, cancellationToken), static (i, s) => i.AggregateAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<TResult>> AggregateAsync<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.AggregateAsync(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void AggregateToCollection<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollection(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void AggregateToCollection<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollection(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task AggregateToCollectionAsync<TResult>(PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollectionAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task AggregateToCollectionAsync<TResult>(IClientSessionHandle session, PipelineDefinition<NoPipelineInput, TResult> pipeline, AggregateOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.AggregateToCollectionAsync(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateCollection(string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (name, options, cancellationToken), static (i, s) => i.CreateCollection(s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateCollection(IClientSessionHandle session, string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, name, options, cancellationToken), static (i, s) => i.CreateCollection(s.session, s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateCollectionAsync(string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (name, options, cancellationToken), static (i, s) => i.CreateCollectionAsync(s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateCollectionAsync(IClientSessionHandle session, string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, name, options, cancellationToken), static (i, s) => i.CreateCollectionAsync(s.session, s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateView<TDocument, TResult>(string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (viewName, viewOn, pipeline, options, cancellationToken), static (i, s) => i.CreateView(s.viewName, s.viewOn, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateView<TDocument, TResult>(IClientSessionHandle session, string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, viewName, viewOn, pipeline, options, cancellationToken), static (i, s) => i.CreateView(s.session, s.viewName, s.viewOn, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateViewAsync<TDocument, TResult>(string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (viewName, viewOn, pipeline, options, cancellationToken), static (i, s) => i.CreateViewAsync(s.viewName, s.viewOn, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateViewAsync<TDocument, TResult>(IClientSessionHandle session, string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, viewName, viewOn, pipeline, options, cancellationToken), static (i, s) => i.CreateViewAsync(s.session, s.viewName, s.viewOn, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(string name, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (name, cancellationToken), static (i, s) => i.DropCollection(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (name, options, cancellationToken), static (i, s) => i.DropCollection(s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, name, cancellationToken), static (i, s) => i.DropCollection(s.session, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(IClientSessionHandle session, string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, name, options, cancellationToken), static (i, s) => i.DropCollection(s.session, s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(string name, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (name, cancellationToken), static (i, s) => i.DropCollectionAsync(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (name, options, cancellationToken), static (i, s) => i.DropCollectionAsync(s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, name, cancellationToken), static (i, s) => i.DropCollectionAsync(s.session, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(IClientSessionHandle session, string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, name, options, cancellationToken), static (i, s) => i.DropCollectionAsync(s.session, s.name, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IMongoCollection<TDocument> GetCollection<TDocument>(string name, MongoCollectionSettings? settings = null) =>
        new ReleasableMongoCollection<TDocument>(this, Guarded().GetCollection<TDocument>(name, settings));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListCollectionNames(ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (options, cancellationToken), static (i, s) => i.ListCollectionNames(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListCollectionNames(IClientSessionHandle session, ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (session, options, cancellationToken), static (i, s) => i.ListCollectionNames(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListCollectionNamesAsync(ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListCollectionNamesAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListCollectionNamesAsync(IClientSessionHandle session, ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListCollectionNamesAsync(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListCollections(ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (options, cancellationToken), static (i, s) => i.ListCollections(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListCollections(IClientSessionHandle session, ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (session, options, cancellationToken), static (i, s) => i.ListCollections(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListCollectionsAsync(ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListCollectionsAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListCollectionsAsync(IClientSessionHandle session, ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListCollectionsAsync(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void RenameCollection(string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (oldName, newName, options, cancellationToken), static (i, s) => i.RenameCollection(s.oldName, s.newName, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void RenameCollection(IClientSessionHandle session, string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, oldName, newName, options, cancellationToken), static (i, s) => i.RenameCollection(s.session, s.oldName, s.newName, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task RenameCollectionAsync(string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (oldName, newName, options, cancellationToken), static (i, s) => i.RenameCollectionAsync(s.oldName, s.newName, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task RenameCollectionAsync(IClientSessionHandle session, string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, oldName, newName, options, cancellationToken), static (i, s) => i.RenameCollectionAsync(s.session, s.oldName, s.newName, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public TResult RunCommand<TResult>(Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (command, readPreference, cancellationToken), static (i, s) => i.RunCommand(s.command, s.readPreference, s.cancellationToken));

    /// <inheritdoc/>
    public TResult RunCommand<TResult>(IClientSessionHandle session, Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (session, command, readPreference, cancellationToken), static (i, s) => i.RunCommand(s.session, s.command, s.readPreference, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TResult> RunCommandAsync<TResult>(Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (command, readPreference, cancellationToken), static (i, s) => i.RunCommandAsync(s.command, s.readPreference, s.cancellationToken));

    /// <inheritdoc/>
    public Task<TResult> RunCommandAsync<TResult>(IClientSessionHandle session, Command<TResult> command, ReadPreference? readPreference = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (session, command, readPreference, cancellationToken), static (i, s) => i.RunCommandAsync(s.session, s.command, s.readPreference, s.cancellationToken));

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (pipeline, options, cancellationToken), static (i, s) => i.Watch(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.Run(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.Watch(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (pipeline, options, cancellationToken), static (i, s) => i.WatchAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunAsync(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.WatchAsync(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IMongoDatabase WithReadConcern(ReadConcern readConcern) => new ReleasableMongoDatabase(Guarded().WithReadConcern(readConcern), Release);

    /// <inheritdoc/>
    public IMongoDatabase WithReadPreference(ReadPreference readPreference) => new ReleasableMongoDatabase(Guarded().WithReadPreference(readPreference), Release);

    /// <inheritdoc/>
    public IMongoDatabase WithWriteConcern(WriteConcern writeConcern) => new ReleasableMongoDatabase(Guarded().WithWriteConcern(writeConcern), Release);

    IMongoDatabase Guarded()
    {
        Release.ThrowIfUnavailable();
        return inner;
    }
}
