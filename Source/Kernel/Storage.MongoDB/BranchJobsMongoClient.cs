// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Branches;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents the MongoDB client the job storage works through, which keeps the jobs of a branch in suffixed collections
/// of its origin's database instead of a database of their own. A rehearsal's jobs live in the rehearsal's own database.
/// </summary>
/// <param name="inner">The native client.</param>
/// <param name="scoped">The database names handed to the job storage for rehearsals and branches, by the view each stands for.</param>
/// <remarks>
/// The job storage names collections itself and only lets the database be chosen, so the database name it is given for
/// a branch is a name registered here (<see cref="NameFor"/>); getting that database returns a view of the
/// origin's database that suffixes every collection name.
/// </remarks>
internal sealed class BranchJobsMongoClient(IMongoClient inner, ConcurrentDictionary<string, BranchJobsMongoClient.View> scoped) : IMongoClient
{
    /// <summary>
    /// Initializes a new instance of the <see cref="BranchJobsMongoClient"/> class.
    /// </summary>
    /// <param name="inner">The native client.</param>
    public BranchJobsMongoClient(IMongoClient inner)
        : this(inner, new ConcurrentDictionary<string, View>(StringComparer.Ordinal))
    {
    }

    /// <inheritdoc/>
    public ICluster Cluster => inner.Cluster;

    /// <inheritdoc/>
    public MongoClientSettings Settings => inner.Settings;

    /// <summary>
    /// Get the database name to give the job storage for a namespace.
    /// </summary>
    /// <param name="databaseName">The name of the namespace's database.</param>
    /// <param name="namespace">The namespace, possibly addressing a rehearsal or branch.</param>
    /// <returns>The database name for main and a rehearsal; for a branch a registered name standing for the suffixed view.</returns>
    public string NameFor(string databaseName, Concepts.EventStoreNamespaceName @namespace)
    {
        var suffix = BranchScope.EventStoreSuffixOf(@namespace);
        if (suffix.IsNone)
        {
            return databaseName;
        }

        var name = suffix.Apply(databaseName);
        scoped.TryAdd(name, new View(databaseName, suffix));
        return name;
    }

    /// <inheritdoc/>
    public ClientBulkWriteResult BulkWrite(IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.BulkWrite(models, options, cancellationToken);

    /// <inheritdoc/>
    public ClientBulkWriteResult BulkWrite(IClientSessionHandle session, IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.BulkWrite(session, models, options, cancellationToken);

    /// <inheritdoc/>
    public Task<ClientBulkWriteResult> BulkWriteAsync(IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.BulkWriteAsync(models, options, cancellationToken);

    /// <inheritdoc/>
    public Task<ClientBulkWriteResult> BulkWriteAsync(IClientSessionHandle session, IReadOnlyList<BulkWriteModel> models, ClientBulkWriteOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.BulkWriteAsync(session, models, options, cancellationToken);

    /// <inheritdoc/>
    public void DropDatabase(string name, CancellationToken cancellationToken = default) =>
        DropDatabaseAsync(name, cancellationToken).GetAwaiter().GetResult();

    /// <inheritdoc/>
    public void DropDatabase(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        DropDatabaseAsync(session, name, cancellationToken).GetAwaiter().GetResult();

    /// <inheritdoc/>
    public Task DropDatabaseAsync(string name, CancellationToken cancellationToken = default) =>
        scoped.TryGetValue(name, out var view) ? DropCollections(view.Get(inner, null), cancellationToken) : inner.DropDatabaseAsync(name, cancellationToken);

    /// <inheritdoc/>
    public Task DropDatabaseAsync(IClientSessionHandle session, string name, CancellationToken cancellationToken = default) =>
        scoped.TryGetValue(name, out var view) ? DropCollections(view.Get(inner, null), cancellationToken) : inner.DropDatabaseAsync(session, name, cancellationToken);

    /// <inheritdoc/>
    public IMongoDatabase GetDatabase(string name, MongoDatabaseSettings? settings = null) =>
        scoped.TryGetValue(name, out var view) ? view.Get(inner, settings) : inner.GetDatabase(name, settings);

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNames(cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNames(options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNames(session, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<string> ListDatabaseNames(IClientSessionHandle session, ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNames(session, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNamesAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNamesAsync(options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNamesAsync(session, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<string>> ListDatabaseNamesAsync(IClientSessionHandle session, ListDatabaseNamesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabaseNamesAsync(session, options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(CancellationToken cancellationToken = default) =>
        inner.ListDatabases(cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabases(options, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        inner.ListDatabases(session, cancellationToken);

    /// <inheritdoc/>
    public IAsyncCursor<BsonDocument> ListDatabases(IClientSessionHandle session, ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabases(session, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(CancellationToken cancellationToken = default) =>
        inner.ListDatabasesAsync(cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabasesAsync(options, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(IClientSessionHandle session, CancellationToken cancellationToken = default) =>
        inner.ListDatabasesAsync(session, cancellationToken);

    /// <inheritdoc/>
    public Task<IAsyncCursor<BsonDocument>> ListDatabasesAsync(IClientSessionHandle session, ListDatabasesOptions options, CancellationToken cancellationToken = default) =>
        inner.ListDatabasesAsync(session, options, cancellationToken);

    /// <inheritdoc/>
    public IClientSessionHandle StartSession(ClientSessionOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.StartSession(options, cancellationToken);

    /// <inheritdoc/>
    public Task<IClientSessionHandle> StartSessionAsync(ClientSessionOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.StartSessionAsync(options, cancellationToken);

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.Watch<TResult>(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public IChangeStreamCursor<TResult> Watch<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.Watch<TResult>(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.WatchAsync<TResult>(pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public Task<IChangeStreamCursor<TResult>> WatchAsync<TResult>(IClientSessionHandle session, PipelineDefinition<ChangeStreamDocument<BsonDocument>, TResult> pipeline, ChangeStreamOptions? options = null, CancellationToken cancellationToken = default) =>
        inner.WatchAsync<TResult>(session, pipeline, options, cancellationToken);

    /// <inheritdoc/>
    public IMongoClient WithReadConcern(ReadConcern readConcern) =>
        new BranchJobsMongoClient(inner.WithReadConcern(readConcern), scoped);

    /// <inheritdoc/>
    public IMongoClient WithReadPreference(ReadPreference readPreference) =>
        new BranchJobsMongoClient(inner.WithReadPreference(readPreference), scoped);

    /// <inheritdoc/>
    public IMongoClient WithWriteConcern(WriteConcern writeConcern) =>
        new BranchJobsMongoClient(inner.WithWriteConcern(writeConcern), scoped);

    /// <inheritdoc/>
    public void Dispose()
    {
        // The native client is shared by the provider and outlives this view of it.
    }

    static async Task DropCollections(IMongoDatabase database, CancellationToken cancellationToken)
    {
        using var names = await database.ListCollectionNamesAsync(cancellationToken: cancellationToken);
        foreach (var name in await names.ToListAsync(cancellationToken))
        {
            await database.DropCollectionAsync(name, cancellationToken);
        }
    }

    /// <summary>
    /// Represents the namespace database and suffix a registered database name stands for.
    /// </summary>
    /// <param name="DatabaseName">The name of the namespace's database.</param>
    /// <param name="Suffix">The <see cref="BranchSuffix"/> of the rehearsal or branch.</param>
    internal sealed record View(string DatabaseName, BranchSuffix Suffix)
    {
        /// <summary>
        /// Gets the release state of the view, which is never released: the native client outlives it.
        /// </summary>
        [System.Diagnostics.CodeAnalysis.SuppressMessage("Reliability", "CA2000:Dispose objects before losing scope", Justification = "The view lives as long as the job storage and is never released.")]
        MongoDatabaseRelease Release { get; } = new(DatabaseName);

        /// <summary>
        /// Get the suffixed view of the database.
        /// </summary>
        /// <param name="client">The native client.</param>
        /// <param name="settings">Optional database settings.</param>
        /// <returns>A database handle that names every collection with the suffix.</returns>
        public IMongoDatabase Get(IMongoClient client, MongoDatabaseSettings? settings) =>
            new ReleasableMongoDatabase(client.GetDatabase(DatabaseName, settings), Release, Suffix);
    }
}
