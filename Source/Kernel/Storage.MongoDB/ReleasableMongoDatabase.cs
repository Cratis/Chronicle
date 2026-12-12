// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// A database handle that refuses operations after release without disposing the shared client.
/// </summary>
/// <param name="inner">The native database.</param>
/// <param name="release">The release state shared by this handle and its derivatives.</param>
/// <param name="suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch the handle is a view of; none for main.</param>
/// <remarks>
/// A rehearsal or branch keeps its collections in the database of the namespace it belongs to, named with its suffix.
/// A suffixed handle shows only those: every collection name given to it is suffixed, collections it hands out return
/// it as their database, and it lists only its own collections, by the names main has for them. A name that already
/// carries the suffix, such as one read from a collection's namespace, is used as it is.
/// </remarks>
internal sealed class ReleasableMongoDatabase(IMongoDatabase inner, MongoDatabaseRelease release, BranchSuffix? suffix = null) : IMongoDatabase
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

    /// <summary>
    /// Gets the <see cref="BranchSuffix"/> collection names are given; <see cref="BranchSuffix.None"/> for main.
    /// </summary>
    internal BranchSuffix Suffix { get; } = suffix ?? BranchSuffix.None;

    bool IsSuffixed => !Suffix.IsNone;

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
        Release.RunVoid(inner, (name, options, cancellationToken), (i, s) => i.CreateCollection(Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateCollection(IClientSessionHandle session, string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, name, options, cancellationToken), (i, s) => i.CreateCollection(s.session, Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateCollectionAsync(string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (name, options, cancellationToken), (i, s) => i.CreateCollectionAsync(Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateCollectionAsync(IClientSessionHandle session, string name, CreateCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, name, options, cancellationToken), (i, s) => i.CreateCollectionAsync(s.session, Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateView<TDocument, TResult>(string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (viewName, viewOn, pipeline, options, cancellationToken), (i, s) => i.CreateView(Named(s.viewName), Named(s.viewOn), s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void CreateView<TDocument, TResult>(IClientSessionHandle session, string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, viewName, viewOn, pipeline, options, cancellationToken), (i, s) => i.CreateView(s.session, Named(s.viewName), Named(s.viewOn), s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateViewAsync<TDocument, TResult>(string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (viewName, viewOn, pipeline, options, cancellationToken), (i, s) => i.CreateViewAsync(Named(s.viewName), Named(s.viewOn), s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task CreateViewAsync<TDocument, TResult>(IClientSessionHandle session, string viewName, string viewOn, PipelineDefinition<TDocument, TResult> pipeline, CreateViewOptions<TDocument>? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, viewName, viewOn, pipeline, options, cancellationToken), (i, s) => i.CreateViewAsync(s.session, Named(s.viewName), Named(s.viewOn), s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(string name, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (name, cancellationToken), (i, s) => i.DropCollection(Named(s.name), s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (name, options, cancellationToken), (i, s) => i.DropCollection(Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, name, cancellationToken), (i, s) => i.DropCollection(s.session, Named(s.name), s.cancellationToken));

    /// <inheritdoc/>
    public void DropCollection(IClientSessionHandle session, string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, name, options, cancellationToken), (i, s) => i.DropCollection(s.session, Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(string name, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (name, cancellationToken), (i, s) => i.DropCollectionAsync(Named(s.name), s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (name, options, cancellationToken), (i, s) => i.DropCollectionAsync(Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, name, cancellationToken), (i, s) => i.DropCollectionAsync(s.session, Named(s.name), s.cancellationToken));

    /// <inheritdoc/>
    public Task DropCollectionAsync(IClientSessionHandle session, string name, DropCollectionOptions options, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, name, options, cancellationToken), (i, s) => i.DropCollectionAsync(s.session, Named(s.name), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IMongoCollection<TDocument> GetCollection<TDocument>(string name, MongoCollectionSettings? settings = null) =>
        new ReleasableMongoCollection<TDocument>(this, Guarded().GetCollection<TDocument>(Named(name), settings));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListCollectionNames(ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        IsSuffixed
            ? ListOwnCollectionNames(options, Release.Run(inner, cancellationToken, static (i, s) => i.ListCollectionNames(cancellationToken: s)))
            : Release.Run(inner, (options, cancellationToken), static (i, s) => i.ListCollectionNames(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListCollectionNames(IClientSessionHandle session, ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default) =>
        IsSuffixed
            ? ListOwnCollectionNames(options, Release.Run(inner, (session, cancellationToken), static (i, s) => i.ListCollectionNames(s.session, cancellationToken: s.cancellationToken)))
            : Release.Run(inner, (session, options, cancellationToken), static (i, s) => i.ListCollectionNames(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListCollectionNamesAsync(ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (IsSuffixed)
        {
            return ListOwnCollectionNamesAsync(options, null, cancellationToken);
        }

        return Release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListCollectionNamesAsync(s.options, s.cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListCollectionNamesAsync(IClientSessionHandle session, ListCollectionNamesOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (IsSuffixed)
        {
            return ListOwnCollectionNamesAsync(options, session, cancellationToken);
        }

        return Release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListCollectionNamesAsync(s.session, s.options, s.cancellationToken));
    }

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListCollections(ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        IsSuffixed
            ? ListOwnCollections(options, Release.Run(inner, cancellationToken, static (i, s) => i.ListCollections(cancellationToken: s)))
            : Release.Run(inner, (options, cancellationToken), static (i, s) => i.ListCollections(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListCollections(IClientSessionHandle session, ListCollectionsOptions? options = null, CancellationToken cancellationToken = default) =>
        IsSuffixed
            ? ListOwnCollections(options, Release.Run(inner, (session, cancellationToken), static (i, s) => i.ListCollections(s.session, cancellationToken: s.cancellationToken)))
            : Release.Run(inner, (session, options, cancellationToken), static (i, s) => i.ListCollections(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListCollectionsAsync(ListCollectionsOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (IsSuffixed)
        {
            return ListOwnCollectionsAsync(options, null, cancellationToken);
        }

        return Release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListCollectionsAsync(s.options, s.cancellationToken));
    }

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListCollectionsAsync(IClientSessionHandle session, ListCollectionsOptions? options = null, CancellationToken cancellationToken = default)
    {
        if (IsSuffixed)
        {
            return ListOwnCollectionsAsync(options, session, cancellationToken);
        }

        return Release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListCollectionsAsync(s.session, s.options, s.cancellationToken));
    }

    /// <inheritdoc/>
    public void RenameCollection(string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (oldName, newName, options, cancellationToken), (i, s) => i.RenameCollection(Named(s.oldName), Named(s.newName), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void RenameCollection(IClientSessionHandle session, string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunVoid(inner, (session, oldName, newName, options, cancellationToken), (i, s) => i.RenameCollection(s.session, Named(s.oldName), Named(s.newName), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task RenameCollectionAsync(string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (oldName, newName, options, cancellationToken), (i, s) => i.RenameCollectionAsync(Named(s.oldName), Named(s.newName), s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task RenameCollectionAsync(IClientSessionHandle session, string oldName, string newName, RenameCollectionOptions? options = null, CancellationToken cancellationToken = default) =>
        Release.RunTask(inner, (session, oldName, newName, options, cancellationToken), (i, s) => i.RenameCollectionAsync(s.session, Named(s.oldName), Named(s.newName), s.options, s.cancellationToken));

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
    public IMongoDatabase WithReadConcern(ReadConcern readConcern) => new ReleasableMongoDatabase(Guarded().WithReadConcern(readConcern), Release, Suffix);

    /// <inheritdoc/>
    public IMongoDatabase WithReadPreference(ReadPreference readPreference) => new ReleasableMongoDatabase(Guarded().WithReadPreference(readPreference), Release, Suffix);

    /// <inheritdoc/>
    public IMongoDatabase WithWriteConcern(WriteConcern writeConcern) => new ReleasableMongoDatabase(Guarded().WithWriteConcern(writeConcern), Release, Suffix);

    /// <summary>
    /// Get a view of the same database for a rehearsal or branch.
    /// </summary>
    /// <param name="viewSuffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    /// <returns>A handle sharing the release state, naming its collections with the suffix.</returns>
    internal ReleasableMongoDatabase WithSuffix(BranchSuffix viewSuffix) => new(inner, Release, viewSuffix);

    /// <summary>
    /// Get the physical name of a collection as this handle names it.
    /// </summary>
    /// <param name="name">The name main has for the collection.</param>
    /// <returns>The name, suffixed for a rehearsal or branch.</returns>
    internal string Named(string name) => IsSuffixed && !BranchCollectionNames.Owned([name], Suffix).Any()
        ? BranchCollectionNames.For(inner.DatabaseNamespace.DatabaseName, name, Suffix)
        : name;

    BranchCollectionCursor<string> ListOwnCollectionNames(ListCollectionNamesOptions? options, IAsyncCursor<string> all)
    {
        using (all)
        {
            var own = BranchCollectionNames.Owned(all.ToEnumerable(), Suffix);
            return new BranchCollectionCursor<string>([.. BranchCollectionNames.Matching(own, options?.Filter)]);
        }
    }

    async Task<IAsyncCursor<string>> ListOwnCollectionNamesAsync(ListCollectionNamesOptions? options, IClientSessionHandle? session, CancellationToken cancellationToken)
    {
        var all = session is null
            ? await Release.RunAsync(inner, cancellationToken, static (i, s) => i.ListCollectionNamesAsync(cancellationToken: s))
            : await Release.RunAsync(inner, (session, cancellationToken), static (i, s) => i.ListCollectionNamesAsync(s.session, cancellationToken: s.cancellationToken));
        return ListOwnCollectionNames(options, all);
    }

    BranchCollectionCursor<BsonDocument> ListOwnCollections(ListCollectionsOptions? options, IAsyncCursor<BsonDocument> all)
    {
        using (all)
        {
            var own = all.ToEnumerable()
                .Select(collection => (Collection: collection, Name: BranchCollectionNames.Owned([collection["name"].AsString], Suffix).FirstOrDefault()))
                .Where(_ => _.Name is not null)
                .ToDictionary(_ => _.Name!, _ => _.Collection.Set("name", _.Name), StringComparer.Ordinal);
            return new BranchCollectionCursor<BsonDocument>([.. BranchCollectionNames.Matching(own.Keys, options?.Filter).Select(name => own[name])]);
        }
    }

    async Task<IAsyncCursor<BsonDocument>> ListOwnCollectionsAsync(ListCollectionsOptions? options, IClientSessionHandle? session, CancellationToken cancellationToken)
    {
        var all = session is null
            ? await Release.RunAsync(inner, cancellationToken, static (i, s) => i.ListCollectionsAsync(cancellationToken: s))
            : await Release.RunAsync(inner, (session, cancellationToken), static (i, s) => i.ListCollectionsAsync(s.session, cancellationToken: s.cancellationToken));
        return ListOwnCollections(options, all);
    }

    IMongoDatabase Guarded()
    {
        Release.ThrowIfUnavailable();
        return inner;
    }
}
