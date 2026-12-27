// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.DependencyInjection;
using MongoDB.Bson;
using MongoDB.Driver;
using MongoDB.Driver.Core.Clusters;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Proves the behavior needed by text time containers and sweeps abandoned proof containers.
/// </summary>
/// <param name="sweep">The operation that removes stale proof containers.</param>
/// <param name="prove">The operation that checks the server.</param>
[Singleton]
internal sealed class TimesOfDayAsTextProof(Func<IMongoDatabase, CancellationToken, Task> sweep, Func<IMongoDatabase, CancellationToken, Task> prove)
{
    /// <summary>
    /// The reserved prefix for proof containers. The suffix is a timestamped ObjectId.
    /// </summary>
    internal const string Prefix = WellKnownCollectionNames.CapabilityProbePrefix + "text_";

    const string ProofField = "__cratis_times_of_day_proof";
    const int Unauthorized = 13;
    const int ValidationFailed = 121;
    const string Earlier = "08:30:00.0000001";
    const string Later = "08:30:00.0000002";
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(30);
    static readonly TimeSpan _cleanupTimeout = TimeSpan.FromSeconds(5);

    readonly ConcurrentDictionary<(ClusterId Cluster, string Database), Lazy<Task>> _proofs = new();
    readonly ConcurrentDictionary<(ClusterId Cluster, string Database), Lazy<Task>> _sweeps = new();

    /// <summary>
    /// Initializes a new instance of the <see cref="TimesOfDayAsTextProof"/> class.
    /// </summary>
    public TimesOfDayAsTextProof()
        : this(Sweep, Prove)
    {
    }

    /// <summary>
    /// Gets the validator of a proof container: the one of a text time container with a condition no read model container has.
    /// </summary>
    /// <remarks>
    /// A read model can have any container name, also one that looks like a proof container. The sweep drops only what has
    /// this validator, so it can never drop a read model.
    /// </remarks>
    internal static BsonDocument Validator => new(
        "$and",
        new BsonArray(TextTimeContainer.Validator["$and"].AsBsonArray) { new BsonDocument(ProofField, new BsonDocument("$exists", false)) });

    /// <summary>
    /// Ensures the database has been swept and proved.
    /// </summary>
    /// <remarks>
    /// The proof is the only step that bypasses validation, and MongoDB grants that right per database. A client has one
    /// credential, so its cluster and the database identify what has been proved.
    /// </remarks>
    /// <param name="database">The resolved read-model database.</param>
    /// <returns>Awaitable task.</returns>
    internal async Task Ensure(IMongoDatabase database)
    {
        var key = (database.GetNativeClient().Cluster.ClusterId, database.DatabaseNamespace.DatabaseName);
        await Once(_sweeps, sweep);
        await Once(_proofs, prove);

        async Task Once(ConcurrentDictionary<(ClusterId Cluster, string Database), Lazy<Task>> cache, Func<IMongoDatabase, CancellationToken, Task> operation)
        {
            var pending = cache.GetOrAdd(key, _ => new Lazy<Task>(async () =>
            {
                using var deadline = new CancellationTokenSource(_timeout);
                try
                {
                    await operation(database, deadline.Token);
                }
                catch (OperationCanceledException) when (deadline.IsCancellationRequested)
                {
                    throw new TimesOfDayAsTextRefused($"The server check on database '{database.DatabaseNamespace.DatabaseName}' timed out.");
                }
            }));
            try
            {
                await pending.Value;
            }
            catch
            {
                cache.TryRemove(new KeyValuePair<(ClusterId Cluster, string Database), Lazy<Task>>(key, pending));
                throw;
            }
        }
    }

    /// <summary>
    /// Checks the real text container, including its write guard and same-database promotion rename.
    /// </summary>
    /// <param name="database">The database in which to run the proof.</param>
    /// <param name="cancellationToken">Cancellation token for the proof, not for its cleanup.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task Prove(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var name = Prefix + ObjectId.GenerateNewId();
        var promoted = Prefix + ObjectId.GenerateNewId();
        var step = "create the container and reserved index";
        var completed = false;
        using var admission = database.Admit();
        try
        {
            await TextTimeContainer.Create(database, name, Validator, cancellationToken);
            step = "write text with the reserved index hint and validation bypass";
            var collection = database.GetCollection<BsonDocument>(name);
            foreach (var time in new[] { Later, Earlier, "09:00:00.0000000" })
            {
                await Write(collection, time, cancellationToken);
            }

            step = "refuse a date write without the validation bypass";
            try
            {
                await collection.InsertOneAsync(new BsonDocument("_id", new BsonDateTime(0)), cancellationToken: cancellationToken);
                throw Refusal(database, step);
            }
            catch (MongoWriteException exception) when (exception.WriteError?.Code == ValidationFailed)
            {
                // The server must refuse a regular write; only Chronicle's bypassed writes may succeed.
            }

            step = "read the indexed range of text times in order";
            await CheckRange(collection, cancellationToken);
            step = "rename the container in the same database";
            await database.RenameCollectionAsync(name, promoted, cancellationToken: cancellationToken);
            cancellationToken.ThrowIfCancellationRequested();
            step = "refuse a hinted write to a container that does not exist";
            try
            {
                await Write(collection, Later, cancellationToken);
                throw Refusal(database, step);
            }
            catch (Exception exception) when (TimeFormatRefusal.IsMissingHint(exception))
            {
                // The rename took the container away; the write may not create one without the validator.
            }

            step = "read the same indexed range after promotion";
            await CheckRange(database.GetCollection<BsonDocument>(promoted), cancellationToken);
            completed = true;
        }
        catch (Exception exception) when (IsServerFailure(exception))
        {
            throw Refusal(database, step, exception);
        }
        finally
        {
            using var deadline = new CancellationTokenSource(_cleanupTimeout);
            try
            {
                // A failed or cancelled rename may already have applied on the server.
                await Task.WhenAll(database.DropCollectionAsync(name, deadline.Token), database.DropCollectionAsync(promoted, deadline.Token));
            }
            catch (Exception exception) when (IsServerFailure(exception) || exception is OperationCanceledException)
            {
                if (completed) throw Refusal(database, "remove the temporary proof containers", exception);
                // Preserve the original failure. A later sweep can remove a leftover.
            }
        }
    }

    static Task Write(IMongoCollection<BsonDocument> collection, string time, CancellationToken cancellationToken) =>
        collection.UpdateOneAsync(
            new BsonDocument("_id", time),
            new BsonDocument("$set", new BsonDocument("at", time)),
            new UpdateOptions { IsUpsert = true, Hint = TextTimeContainer.IndexName, BypassDocumentValidation = true },
            cancellationToken);

    static async Task CheckRange(IMongoCollection<BsonDocument> collection, CancellationToken cancellationToken)
    {
        var filter = new BsonDocument("_id", new BsonDocument { { "$gte", Earlier }, { "$lte", Later } });
        var options = new FindOptions<BsonDocument> { Hint = TextTimeContainer.IndexName, Sort = new BsonDocument("_id", 1) };

        // The client may prefer secondaries, and one that is behind does not have what was just written or renamed.
        using var cursor = await collection.WithReadPreference(ReadPreference.Primary).FindAsync(filter, options, cancellationToken);
        var documents = await cursor.ToListAsync(cancellationToken);
        if (!documents.Select(document => document.GetValue("at", BsonNull.Value)).SequenceEqual(new BsonValue[] { Earlier, Later }))
        {
            throw Refusal(collection.Database, "read the indexed range of text times in order");
        }
    }

    static async Task Sweep(IMongoDatabase database, CancellationToken cancellationToken)
    {
        var cutoff = DateTime.UtcNow.AddMinutes(-10);
        try
        {
            using var cursor = await database.ListCollectionsAsync(
                new ListCollectionsOptions { Filter = new BsonDocument("name", new BsonRegularExpression($"^{Prefix}")) }, cancellationToken);
            while (await cursor.MoveNextAsync(cancellationToken))
            {
                foreach (var listed in cursor.Current)
                {
                    var name = listed["name"].AsString;
                    if (name.StartsWith(Prefix, StringComparison.Ordinal) && ObjectId.TryParse(name[Prefix.Length..], out var id) &&
                        id.CreationTime < cutoff && IsProofContainer(listed))
                    {
                        await database.DropCollectionAsync(name, cancellationToken);
                    }
                }
            }
        }
        catch (Exception exception) when (IsServerFailure(exception))
        {
            throw Refusal(database, "sweep abandoned proof containers", exception);
        }
    }

    static bool IsProofContainer(BsonDocument listed) =>
        listed.TryGetValue("options", out var options) &&
        options.AsBsonDocument.TryGetValue("validator", out var validator) &&
        validator == Validator;

    static bool IsServerFailure(Exception exception) => exception is MongoException or TimeoutException or NotSupportedException;

    static TimesOfDayAsTextRefused Refusal(IMongoDatabase database, string step, Exception? exception = null)
    {
        int? code = exception switch
        {
            MongoCommandException command => command.Code,
            MongoWriteException { WriteError: { } error } => error.Code,
            _ => null
        };
        var details = code is null ? string.Empty : $" (MongoDB code {code})";
        var permissions = code == Unauthorized ? " Check the documented MongoDB permissions, including bypassDocumentValidation." : string.Empty;
        return new($"The server check on database '{database.DatabaseNamespace.DatabaseName}' could not {step}{details}.{permissions}");
    }
}
