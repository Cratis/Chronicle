// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using System.Text.RegularExpressions;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage.Events.Constraints;
using Cratis.Chronicle.Storage.MongoDB.Schema;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Events.Constraints;

/// <summary>
/// Represents an implementation of <see cref="IUniqueConstraintsStorage"/>.
/// </summary>
/// <param name="eventStoreNamespaceDatabase"><see cref="IEventStoreNamespaceDatabase"/> for the storage.</param>
/// <param name="eventSequenceId"><see cref="EventSequenceId"/> for the storage.</param>
/// <param name="logger"><see cref="ILogger"/> for logging.</param>
public partial class UniqueConstraintsStorage(
    IEventStoreNamespaceDatabase eventStoreNamespaceDatabase,
    EventSequenceId eventSequenceId,
    ILogger<UniqueConstraintsStorage> logger) : IUniqueConstraintsBatchStorage
{
    const string ValueIndexName = "value";
    const string SubjectIndexName = "subject";
    readonly ConcurrentDictionary<string, Lazy<Task<IndexFailure?>>> _indexEnsures = new(StringComparer.Ordinal);
    readonly TimeProvider _timeProvider = TimeProvider.System;
    readonly TimeSpan _indexDenialBackoff = TimeSpan.FromSeconds(30);

    /// <summary>
    /// Initializes a new instance of the <see cref="UniqueConstraintsStorage"/> class with a configurable index denial backoff.
    /// </summary>
    /// <param name="eventStoreNamespaceDatabase">The namespace database for the storage.</param>
    /// <param name="eventSequenceId">The event sequence for the storage.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="timeProvider">The clock used to measure time since an index denial.</param>
    /// <param name="indexDenialBackoff">The delay before retrying index provisioning after a denial.</param>
    internal UniqueConstraintsStorage(
        IEventStoreNamespaceDatabase eventStoreNamespaceDatabase,
        EventSequenceId eventSequenceId,
        ILogger<UniqueConstraintsStorage> logger,
        TimeProvider timeProvider,
        TimeSpan indexDenialBackoff)
        : this(eventStoreNamespaceDatabase, eventSequenceId, logger)
    {
        _timeProvider = timeProvider;
        _indexDenialBackoff = indexDenialBackoff;
    }

    /// <summary>
    /// Gets the pattern matching existing uniqueness claim collections.
    /// </summary>
    internal static string CollectionNamePattern => @"^.+\+.+\+constraint$";

    /// <summary>
    /// Gets the per-value owner lookup index.
    /// </summary>
    internal static CreateIndexModel<UniqueConstraintValueIndex> OwnerIndex { get; } =
        new(Builders<UniqueConstraintValueIndex>.IndexKeys.Ascending(_ => _.EventSourceId), new CreateIndexOptions { Name = "owner" });

    /// <inheritdoc/>
    public async Task ClearValues(UniqueConstraintDefinition definition, string scopeKey = "", CancellationToken cancellationToken = default)
    {
        if (definition.Mode == UniqueConstraintMode.PerValue)
        {
            await GetValuesCollectionFor(definition.Name, scopeKey).DeleteManyAsync(Builders<UniqueConstraintValueIndex>.Filter.Empty, cancellationToken);
        }
        else
        {
            await GetCollectionFor(definition.Name, scopeKey).DeleteManyAsync(Builders<UniqueConstraintIndex>.Filter.Empty, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public async Task<IEnumerable<UniqueConstraintValue>> GetFor(EventSourceId eventSourceId, UniqueConstraintDefinition definition, string scopeKey = "", CancellationToken cancellationToken = default)
    {
        if (definition.Mode == UniqueConstraintMode.PerValue)
        {
            using var cursor = await GetValuesCollectionFor(definition.Name, scopeKey).FindAsync(row => row.EventSourceId == eventSourceId, cancellationToken: cancellationToken);
            return (await cursor.ToListAsync(cancellationToken)).Select(row => row.Value).ToArray();
        }

        using var sources = await GetCollectionFor(definition.Name, scopeKey).FindAsync(row => row.EventSourceId == eventSourceId, cancellationToken: cancellationToken);
        return (await sources.ToListAsync(cancellationToken)).Select(row => row.Value).ToArray();
    }

    /// <inheritdoc/>
    public async IAsyncEnumerable<UniqueConstraintValue> GetForStream(EventSourceId eventSourceId, UniqueConstraintDefinition definition, string scopeKey = "", [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        var values = definition.Mode == UniqueConstraintMode.PerValue
            ? StreamPerValue(eventSourceId, definition, scopeKey, cancellationToken)
            : StreamPerEventSource(eventSourceId, definition, scopeKey, cancellationToken);
        await foreach (var value in values.WithCancellation(cancellationToken))
        {
            yield return value;
        }
    }

    /// <inheritdoc/>
    public async Task<(bool IsAllowed, EventSequenceNumber SequenceNumber)> IsAllowed(EventSourceId eventSourceId, UniqueConstraintDefinition definition, UniqueConstraintValue value, string scopeKey = "", CancellationToken cancellationToken = default)
    {
        if (definition.Mode == UniqueConstraintMode.PerValue)
        {
            var values = GetValuesCollectionFor(definition.Name, scopeKey);
            await EnsureOwnerIndex(values, cancellationToken);
            using var found = await values.FindAsync(_ => _.Value == value, cancellationToken: cancellationToken);
            var entry = await found.FirstOrDefaultAsync(cancellationToken);
            return entry is null ? (true, EventSequenceNumber.Unavailable) : (entry.EventSourceId == eventSourceId, entry.SequenceNumber);
        }

        var collection = GetCollectionFor(definition.Name, scopeKey);
        await EnsureIndex(collection, cancellationToken).ConfigureAwait(false);

        // Note: Case-insensitive comparison is now handled by hashing the value with case normalization
        // before it reaches the storage layer, so we can use a simple equality check here.
        using var result = await collection.FindAsync(_ => _.Value == value, cancellationToken: cancellationToken);
        var existing = await result.FirstOrDefaultAsync(cancellationToken);
        if (existing is not null)
        {
            if (existing.EventSourceId == eventSourceId) return (true, existing.SequenceNumber);

            return (false, existing.SequenceNumber);
        }

        return (true, EventSequenceNumber.Unavailable);
    }

    /// <summary>
    /// Saves a claim using the definition's retention mode.
    /// </summary>
    /// <param name="eventSourceId">The owner.</param>
    /// <param name="definition">The constraint.</param>
    /// <param name="sequenceNumber">The claim's sequence number.</param>
    /// <param name="value">The hashed value.</param>
    /// <param name="scopeKey">The resolved scope.</param>
    /// <param name="subject">The subject whose personal data the value derives from, or null.</param>
    /// <param name="cancellationToken">Cancellation of the write.</param>
    /// <returns>Awaitable task.</returns>
    /// <exception cref="DuplicateUniqueConstraintValue">Another event source owns the value.</exception>
    public async Task Save(EventSourceId eventSourceId, UniqueConstraintDefinition definition, EventSequenceNumber sequenceNumber, UniqueConstraintValue value, string scopeKey = "", Subject? subject = default, CancellationToken cancellationToken = default)
    {
        if (definition.Mode != UniqueConstraintMode.PerValue)
        {
            await SavePerEventSource(eventSourceId, definition.Name, scopeKey, new UniqueConstraintIndex(eventSourceId, value, sequenceNumber, subject?.Value), cancellationToken);
            return;
        }

        var collection = GetValuesCollectionFor(definition.Name, scopeKey);
        await EnsureOwnerIndex(collection, cancellationToken);
        var claim = Builders<UniqueConstraintValueIndex>.Update
            .SetOnInsert(_ => _.Value, value)
            .SetOnInsert(_ => _.EventSourceId, eventSourceId)
            .SetOnInsert(_ => _.SequenceNumber, sequenceNumber);
        var recordSubject = subject is null
            ? Builders<UniqueConstraintValueIndex>.Update.Unset(_ => _.Subject)
            : Builders<UniqueConstraintValueIndex>.Update.Set(_ => _.Subject, subject.Value);
        var update = Builders<UniqueConstraintValueIndex>.Update.Combine(claim, recordSubject);

        try
        {
            await collection.UpdateOneAsync(
                _ => _.Value == value && _.EventSourceId == eventSourceId,
                update,
                new UpdateOptions { IsUpsert = true },
                cancellationToken);
        }
        catch (MongoWriteException error) when (error.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            using var found = await collection.FindAsync(_ => _.Value == value, cancellationToken: cancellationToken);
            var winner = await found.FirstOrDefaultAsync(cancellationToken);
            if (winner?.EventSourceId != eventSourceId)
            {
                throw new DuplicateUniqueConstraintValue(definition.Name, eventSourceId);
            }
        }
    }

    /// <summary>
    /// Releases every claim held by the source in the selected scope.
    /// </summary>
    /// <param name="eventSourceId">The owner.</param>
    /// <param name="definition">The constraint.</param>
    /// <param name="scopeKey">The resolved scope.</param>
    /// <param name="cancellationToken">Cancellation of the write.</param>
    /// <returns>Awaitable task.</returns>
    public async Task Remove(EventSourceId eventSourceId, UniqueConstraintDefinition definition, string scopeKey = "", CancellationToken cancellationToken = default)
    {
        if (definition.Mode == UniqueConstraintMode.PerValue)
        {
            await GetValuesCollectionFor(definition.Name, scopeKey).DeleteManyAsync(_ => _.EventSourceId == eventSourceId, cancellationToken);
        }
        else
        {
            await GetCollectionFor(definition.Name, scopeKey).DeleteOneAsync(_ => _.EventSourceId == eventSourceId, cancellationToken);
        }
    }

    /// <summary>
    /// Releases one value only if the source owns it.
    /// </summary>
    /// <param name="eventSourceId">The owner.</param>
    /// <param name="definition">The constraint.</param>
    /// <param name="value">The value to release.</param>
    /// <param name="scopeKey">The resolved scope.</param>
    /// <param name="cancellationToken">Cancellation of the write.</param>
    /// <returns>Awaitable task.</returns>
    public async Task RemoveValue(EventSourceId eventSourceId, UniqueConstraintDefinition definition, UniqueConstraintValue value, string scopeKey = "", CancellationToken cancellationToken = default) =>
        await GetValuesCollectionFor(definition.Name, scopeKey).DeleteOneAsync(_ => _.Value == value && _.EventSourceId == eventSourceId, cancellationToken);

    /// <inheritdoc/>
    public async Task<(long PerEventSource, long PerValue)> RemoveUnhashedValues(CancellationToken cancellationToken = default)
    {
        var database = eventStoreNamespaceDatabase.GetCollection<UniqueConstraintIndex>($"{eventSequenceId}+constraint").Database;
        var collections = new BsonDocument("name", new BsonRegularExpression($"^{Regex.Escape(eventSequenceId.Value)}\\+.+\\+constraint$"));
        using var names = await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = collections }, cancellationToken);
        var hash = new BsonRegularExpression("\\A[0-9a-f]{64}\\z");

        // Collection names cannot tell the claim modes apart (a constraint or scope may be named "values"),
        // so each delete only matches documents of its own shape: per-event-source rows store the value in a
        // field and the owner in _id, retained per-value rows store the owner in a field and the value in _id.
        var sourceFilter = Builders<UniqueConstraintIndex>.Filter.Exists(row => row.Value) & !Builders<UniqueConstraintIndex>.Filter.Regex(row => row.Value, hash);
        var valueFilter = Builders<UniqueConstraintValueIndex>.Filter.Exists(row => row.EventSourceId) & !Builders<UniqueConstraintValueIndex>.Filter.Regex(row => row.Value, hash);
        long sources = 0;
        long values = 0;
        foreach (var name in await names.ToListAsync(cancellationToken))
        {
            sources += (await eventStoreNamespaceDatabase.GetCollection<UniqueConstraintIndex>(name).DeleteManyAsync(sourceFilter, cancellationToken)).DeletedCount;
            values += (await eventStoreNamespaceDatabase.GetCollection<UniqueConstraintValueIndex>(name).DeleteManyAsync(valueFilter, cancellationToken)).DeletedCount;
        }
        return (sources, values);
    }

    /// <inheritdoc/>
    public async Task RemoveForSubject(Subject subject, CancellationToken cancellationToken = default)
    {
        // Both claim shapes store the subject under the same element, so one typed filter serves every collection.
        var database = eventStoreNamespaceDatabase.GetCollection<UniqueConstraintIndex>($"{eventSequenceId}+constraint").Database;
        var filter = new BsonDocument("name", new BsonRegularExpression($"^{Regex.Escape(eventSequenceId.Value)}\\+.+\\+constraint$"));
        using var names = await database.ListCollectionNamesAsync(new ListCollectionNamesOptions { Filter = filter }, cancellationToken);
        foreach (var name in await names.ToListAsync(cancellationToken))
        {
            await eventStoreNamespaceDatabase.GetCollection<UniqueConstraintIndex>(name).DeleteManyAsync(_ => _.Subject == subject.Value, cancellationToken);
        }
    }

    /// <summary>
    /// Creates a subject lookup index for either claim shape.
    /// </summary>
    /// <typeparam name="TRow">The claim document type.</typeparam>
    /// <param name="subject">The subject field.</param>
    /// <returns>The named subject index.</returns>
    internal static CreateIndexModel<TRow> SubjectIndex<TRow>(System.Linq.Expressions.Expression<Func<TRow, object?>> subject) =>
        new(Builders<TRow>.IndexKeys.Ascending(subject), new CreateIndexOptions { Name = SubjectIndexName, Sparse = true });

    /// <summary>
    /// Creates the value lookup index for a per-event-source claim.
    /// </summary>
    /// <param name="unique">Whether existing data permits uniqueness.</param>
    /// <returns>The named value index.</returns>
    internal static CreateIndexModel<UniqueConstraintIndex> ValueIndex(bool unique) =>
        new(
            Builders<UniqueConstraintIndex>.IndexKeys.Ascending(_ => _.Value),
            new CreateIndexOptions { Name = ValueIndexName, Unique = unique, Background = true });

    /// <summary>
    /// Ensures indexes for a retained per-value claim collection.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="cancellationToken">Cancellation of the operation.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task EnsureOwnerIndexes(IMongoCollection<UniqueConstraintValueIndex> collection, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        await collection.EnsureIndexesAsync(OwnerIndex);
        await CreateSubjectIndex(collection, _ => _.Subject, cancellationToken);
    }

    /// <summary>
    /// Ensures per-event-source indexes, preserving the legacy duplicate-value fallback.
    /// </summary>
    /// <param name="collection">The collection.</param>
    /// <param name="logger">The logger.</param>
    /// <param name="cancellationToken">Cancellation of the operation.</param>
    /// <returns>Awaitable task.</returns>
    internal static async Task EnsureValueIndexes(IMongoCollection<UniqueConstraintIndex> collection, ILogger<UniqueConstraintsStorage> logger, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var existing = await collection.GetIndexNamesAsync().ConfigureAwait(false);
        if (!existing.Contains(ValueIndexName))
        {
            try
            {
                await CreateValueIndex(collection, unique: true, cancellationToken).ConfigureAwait(false);
            }
            catch (MongoCommandException ex) when (ex.Code == 11000 || ex.Message.Contains("E11000", StringComparison.Ordinal))
            {
                // The collection already contains duplicate values from before the unique index existed, so the
                // unique index cannot be built. Fall back to a non-unique index so lookups are still fast; the
                // stored duplicates need to be reconciled before uniqueness can be enforced again.
                logger.FallingBackToNonUniqueIndex(collection.CollectionNamespace.FullName);
                await CreateValueIndex(collection, unique: false, cancellationToken).ConfigureAwait(false);
            }
        }

        if (!existing.Contains(SubjectIndexName))
        {
            await CreateSubjectIndex(collection, _ => _.Subject, cancellationToken).ConfigureAwait(false);
        }
    }

    static Task CreateSubjectIndex<TRow>(IMongoCollection<TRow> collection, System.Linq.Expressions.Expression<Func<TRow, object?>> subject, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return collection.EnsureIndexesAsync(SubjectIndex(subject));
    }

    static async IAsyncEnumerable<UniqueConstraintValue> Drain<TRow>(IAsyncCursor<TRow> cursor, Func<TRow, UniqueConstraintValue> value, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        using (cursor)
        {
            while (await cursor.MoveNextAsync(cancellationToken))
            {
                foreach (var row in cursor.Current) yield return value(row);
            }
        }
    }

    static Task CreateValueIndex(IMongoCollection<UniqueConstraintIndex> collection, bool unique, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return collection.EnsureIndexesAsync(ValueIndex(unique));
    }

    static UpdateDefinition<UniqueConstraintIndex> UpdateCurrentClaim(UniqueConstraintIndex claim)
    {
        var mapping = BsonClassMap.LookupClassMap(typeof(UniqueConstraintIndex));
        var value = mapping.GetMemberMap(nameof(UniqueConstraintIndex.Value)).ElementName;
        var sequence = mapping.GetMemberMap(nameof(UniqueConstraintIndex.SequenceNumber)).ElementName;
        var document = claim.ToBsonDocument();
        var replacement = new BsonDocument(document.Select(element => new BsonElement(element.Name, Literal(element.Value))));
        replacement[sequence] = new BsonDocument("$cond", new BsonArray
        {
            new BsonDocument("$eq", new BsonArray { $"${value}", Literal(document[value]) }),
            $"${sequence}",
            Literal(document[sequence])
        });

        return new PipelineUpdateDefinition<UniqueConstraintIndex>(new BsonDocument[] { new("$replaceWith", replacement) });

        static BsonDocument Literal(BsonValue value) => new("$literal", value);
    }

    async IAsyncEnumerable<UniqueConstraintValue> StreamPerValue(EventSourceId eventSourceId, UniqueConstraintDefinition definition, string scopeKey, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var cursor = await GetValuesCollectionFor(definition.Name, scopeKey).FindAsync(row => row.EventSourceId == eventSourceId, new FindOptions<UniqueConstraintValueIndex> { BatchSize = 100 }, cancellationToken);
        await foreach (var value in Drain(cursor, row => row.Value, cancellationToken)) yield return value;
    }

    async IAsyncEnumerable<UniqueConstraintValue> StreamPerEventSource(EventSourceId eventSourceId, UniqueConstraintDefinition definition, string scopeKey, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        var cursor = await GetCollectionFor(definition.Name, scopeKey).FindAsync(row => row.EventSourceId == eventSourceId, new FindOptions<UniqueConstraintIndex> { BatchSize = 100 }, cancellationToken);
        await foreach (var value in Drain(cursor, row => row.Value, cancellationToken)) yield return value;
    }

    async Task SavePerEventSource(EventSourceId eventSourceId, ConstraintName name, string scopeKey, UniqueConstraintIndex claim, CancellationToken cancellationToken)
    {
        var collection = GetCollectionFor(name, scopeKey);
        await EnsureIndex(collection, cancellationToken).ConfigureAwait(false);
        try
        {
            await collection.UpdateOneAsync(
                u => u.EventSourceId == eventSourceId,
                UpdateCurrentClaim(claim),
                new UpdateOptions { IsUpsert = true },
                cancellationToken);
        }
        catch (MongoWriteException ex) when (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
        {
            throw new DuplicateUniqueConstraintValue(name, eventSourceId);
        }
    }

    IMongoCollection<UniqueConstraintValueIndex> GetValuesCollectionFor(ConstraintName name, string scopeKey) =>
        eventStoreNamespaceDatabase.GetCollection<UniqueConstraintValueIndex>(string.IsNullOrEmpty(scopeKey)
            ? $"{eventSequenceId}+{name}+values+constraint"
            : $"{eventSequenceId}+{name}+{scopeKey}+values+constraint");

    Task EnsureOwnerIndex(IMongoCollection<UniqueConstraintValueIndex> collection, CancellationToken cancellationToken = default) =>
        EnsureOnce(collection.CollectionNamespace.FullName, () => EnsureOwnerIndexes(collection, CancellationToken.None), cancellationToken);

    IMongoCollection<UniqueConstraintIndex> GetCollectionFor(ConstraintName constraintName, string scopeKey = "")
    {
        var collectionName = string.IsNullOrEmpty(scopeKey)
            ? $"{eventSequenceId}+{constraintName}+constraint"
            : $"{eventSequenceId}+{constraintName}+{scopeKey}+constraint";
        return eventStoreNamespaceDatabase.GetCollection<UniqueConstraintIndex>(collectionName);
    }

    Task EnsureIndex(IMongoCollection<UniqueConstraintIndex> collection, CancellationToken cancellationToken = default) =>
        EnsureOnce(collection.CollectionNamespace.FullName, () => EnsureValueIndexes(collection, logger, CancellationToken.None), cancellationToken);

    async Task EnsureOnce(string collectionName, Func<Task> ensure, CancellationToken cancellationToken)
    {
        while (true)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = _indexEnsures.GetOrAdd(
                collectionName,
                static (name, state) => new(() => state.Storage.ProvisionIndexes(name, state.Ensure)),
                (Storage: this, Ensure: ensure));

            // Only callers arriving after a denial can replace it. Remove the specific entry so
            // concurrent callers cannot evict its replacement.
            if (IsDenialExpired(entry))
            {
                _indexEnsures.TryRemove(KeyValuePair.Create(collectionName, entry));
                continue;
            }

            var failure = await entry.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
            failure?.Exception.Throw();
            return;
        }
    }

    bool IsDenialExpired(Lazy<Task<IndexFailure?>> entry)
    {
        if (!entry.IsValueCreated || !entry.Value.IsCompletedSuccessfully)
        {
            return false;
        }

        return entry.Value.GetAwaiter().GetResult()?.DeniedAt is long deniedAt && _timeProvider.GetElapsedTime(deniedAt) >= _indexDenialBackoff;
    }

    async Task<IndexFailure?> ProvisionIndexes(string collectionName, Func<Task> ensure)
    {
        // Report failures to waiting callers without faulting a shared task they can all cancel waiting for.
        try
        {
            await ensure().ConfigureAwait(false);
            return null;
        }
        catch (MongoCommandException exception) when (exception.Code is 13 or 8000)
        {
            logger.ConstraintIndexDenied(collectionName, exception);
            return new(ExceptionDispatchInfo.Capture(exception), _timeProvider.GetTimestamp());
        }
        catch (Exception exception)
        {
            // This attempt still owns the entry. Only completed denials can be removed by waiters.
            _indexEnsures.TryRemove(collectionName, out _);
            return new(ExceptionDispatchInfo.Capture(exception), null);
        }
    }

    /// <summary>
    /// An index provisioning failure, with a retry timestamp only when access was denied.
    /// </summary>
    /// <param name="Exception">The original exception and its dispatch state.</param>
    /// <param name="DeniedAt">The timestamp of the denial, or null if it was not a denial.</param>
    sealed record IndexFailure(ExceptionDispatchInfo Exception, long? DeniedAt);
}
