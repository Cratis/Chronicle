// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Provides access to a MongoDB client while its originating database handle remains valid.
/// </summary>
/// <param name="inner">The native client.</param>
/// <param name="release">The release state of the originating database handle.</param>
/// <param name="ownsClient">Whether the native client was created by a With operation rather than shared by the provider.</param>
internal sealed class ReleasableMongoClient(IMongoClient inner, MongoDatabaseRelease release, bool ownsClient = false) : IMongoClient
{
    /// <inheritdoc/>
    public ICluster Cluster => new ReleasableMongoCluster(Guarded().Cluster, release);

    /// <inheritdoc/>
    public MongoClientSettings Settings => inner.Settings;

    /// <inheritdoc/>
    public ClientBulkWriteResult BulkWrite(IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Serving(models).Run(inner, (models, options, cancellationToken), static (i, s) => i.BulkWrite(s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public ClientBulkWriteResult BulkWrite(IClientSessionHandle session, IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Serving(models).Run(inner, (session, models, options, cancellationToken), static (i, s) => i.BulkWrite(s.session, s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<ClientBulkWriteResult> BulkWriteAsync(IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Serving(models).RunAsync(inner, (models, options, cancellationToken), static (i, s) => i.BulkWriteAsync(s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<ClientBulkWriteResult> BulkWriteAsync(IClientSessionHandle session, IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        Serving(models).RunAsync(inner, (session, models, options, cancellationToken), static (i, s) => i.BulkWriteAsync(s.session, s.models, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public void DropDatabase(string name, CancellationToken cancellationToken = default) =>
        Serving(name).RunVoid(inner, (name, cancellationToken), static (i, s) => i.DropDatabase(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public void DropDatabase(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Serving(name).RunVoid(inner, (session, name, cancellationToken), static (i, s) => i.DropDatabase(s.session, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropDatabaseAsync(string name, CancellationToken cancellationToken = default) =>
        Serving(name).RunTask(inner, (name, cancellationToken), static (i, s) => i.DropDatabaseAsync(s.name, s.cancellationToken));

    /// <inheritdoc/>
    public Task DropDatabaseAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        Serving(name).RunTask(inner, (session, name, cancellationToken), static (i, s) => i.DropDatabaseAsync(s.session, s.name, s.cancellationToken));

    /// <inheritdoc/>
    public IMongoDatabase GetDatabase(string name, MongoDatabaseSettings? settings = null) =>
        new ReleasableMongoDatabase(Guarded(name).GetDatabase(name, settings), release);

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(CancellationToken cancellationToken = default) =>
        release.Run(inner, cancellationToken, static (i, s) => i.ListDatabaseNames(s));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (options, cancellationToken), static (i, s) => i.ListDatabaseNames(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, cancellationToken), static (i, s) => i.ListDatabaseNames(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(IClientSessionHandle session, ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, options, cancellationToken), static (i, s) => i.ListDatabaseNames(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, cancellationToken, static (i, s) => i.ListDatabaseNamesAsync(s));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListDatabaseNamesAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, cancellationToken), static (i, s) => i.ListDatabaseNamesAsync(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(IClientSessionHandle session, ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListDatabaseNamesAsync(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(CancellationToken cancellationToken = default) =>
        release.Run(inner, cancellationToken, static (i, s) => i.ListDatabases(s));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (options, cancellationToken), static (i, s) => i.ListDatabases(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, cancellationToken), static (i, s) => i.ListDatabases(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(IClientSessionHandle session, ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, options, cancellationToken), static (i, s) => i.ListDatabases(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, cancellationToken, static (i, s) => i.ListDatabasesAsync(s));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (options, cancellationToken), static (i, s) => i.ListDatabasesAsync(s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, cancellationToken), static (i, s) => i.ListDatabasesAsync(s.session, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(IClientSessionHandle session, ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, options, cancellationToken), static (i, s) => i.ListDatabasesAsync(s.session, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IClientSessionHandle StartSession(ClientSessionOptions? options = null, CancellationToken cancellationToken = default) =>
        new ReleasableMongoSession(Guarded().StartSession(options, cancellationToken), this, release);

    /// <inheritdoc/>
    public Task<IClientSessionHandle> StartSessionAsync(ClientSessionOptions? options = null, CancellationToken cancellationToken = default) =>
        WrapSession(Guarded().StartSessionAsync(options, cancellationToken));

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (pipeline, options, cancellationToken), static (i, s) => i.Watch(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        release.Run(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.Watch(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (pipeline, options, cancellationToken), static (i, s) => i.WatchAsync(s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        release.RunAsync(inner, (session, pipeline, options, cancellationToken), static (i, s) => i.WatchAsync(s.session, s.pipeline, s.options, s.cancellationToken));

    /// <inheritdoc/>
    public IMongoClient WithReadConcern(ReadConcern readConcern) =>
        new ReleasableMongoClient(Guarded().WithReadConcern(readConcern), release, ownsClient: true);

    /// <inheritdoc/>
    public IMongoClient WithReadPreference(ReadPreference readPreference) =>
        new ReleasableMongoClient(Guarded().WithReadPreference(readPreference), release, ownsClient: true);

    /// <inheritdoc/>
    public IMongoClient WithWriteConcern(WriteConcern writeConcern) =>
        new ReleasableMongoClient(Guarded().WithWriteConcern(writeConcern), release, ownsClient: true);

    /// <inheritdoc/>
    public void Dispose()
    {
        // The connection manager owns shared clients; only dispose driver clones created for this wrapper.
        if (ownsClient)
        {
            inner.Dispose();
        }
    }

    /// <summary>
    /// Admits an operation or transaction on the originating database handle.
    /// </summary>
    /// <returns>The admission scope.</returns>
    internal MongoAdmission Admit() => release.Admit();

    async Task<IClientSessionHandle> WrapSession(Task<IClientSessionHandle> session) =>
        new ReleasableMongoSession(await session.ConfigureAwait(false), this, release);

    IMongoClient Guarded()
    {
        release.ThrowIfUnavailable();
        return inner;
    }

    IMongoClient Guarded(string name)
    {
        Serving(name);
        return inner;
    }

    /// <summary>
    /// Refuses another database than the originating one, because operations are admitted against the originating database.
    /// </summary>
    /// <param name="name">The database the operation reaches.</param>
    /// <returns>The release state that admits the operation.</returns>
    /// <exception cref="CrossDatabaseAccessRefused">The operation reaches another database.</exception>
    MongoDatabaseRelease Serving(string name)
    {
        release.ThrowIfUnavailable();
        if (!string.Equals(name, release.DatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new CrossDatabaseAccessRefused(release.DatabaseName, name);
        }

        return release;
    }

    MongoDatabaseRelease Serving(IReadOnlyList<BulkWriteModel> models)
    {
        release.ThrowIfUnavailable();
        foreach (var model in models ?? [])
        {
            Serving(model.Namespace.DatabaseNamespace.DatabaseName);
        }

        return release;
    }
}
