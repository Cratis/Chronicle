// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Dynamic;
using System.Reactive.Linq;
using System.Runtime.CompilerServices;
using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Diagnostics;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

#pragma warning disable CA1849, MA0042 // MongoDB breaks the Orleans task model internally, so it won't return to the task scheduler
#pragma warning disable SA1201, SA1202, SA1204 // Member ordering

/// <summary>
/// Represents an implementation of <see cref="ISink"/> for working with projections in MongoDB.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="Sink"/> class.
/// </remarks>
/// <param name="readModel">The <see cref="ReadModelDefinition"/> the sink is for.</param>
/// <param name="converter"><see cref="IMongoDBConverter"/> for dealing with conversion.</param>
/// <param name="collections">Provider for <see cref="ISinkCollections"/> to use.</param>
/// <param name="changesetConverter">Provider for <see cref="IChangesetConverter"/> for converting changesets.</param>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between documents and <see cref="ExpandoObject"/>.</param>
/// <param name="changeStreams"><see cref="IReadModelChangeStreams"/> for observing the collections of the read model.</param>
/// <param name="logger"><see cref="ILogger{TCategoryName}"/> for logging.</param>
/// <param name="writes"><see cref="ISinkWrites"/> executing the data writes, fenced or not.</param>
/// <param name="authorizationDiagnostics">The storage authorization diagnostics.</param>
public partial class Sink(
    ReadModelDefinition readModel,
    IMongoDBConverter converter,
    ISinkCollections collections,
    IChangesetConverter changesetConverter,
    IExpandoObjectConverter expandoObjectConverter,
    IReadModelChangeStreams changeStreams,
    ILogger<Sink> logger,
    ISinkWrites writes,
    IStorageAuthorizationDiagnostics authorizationDiagnostics) : ISink, ISinkCompositeKeyLookup, ISinkPagePrefetch, IDisposable
{
    /// <summary>
    /// Initializes a new instance of the <see cref="Sink"/> class with local authorization diagnostics.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> the sink is for.</param>
    /// <param name="converter"><see cref="IMongoDBConverter"/> for dealing with conversion.</param>
    /// <param name="collections">Provider for <see cref="ISinkCollections"/> to use.</param>
    /// <param name="changesetConverter">Provider for <see cref="IChangesetConverter"/> for converting changesets.</param>
    /// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting documents.</param>
    /// <param name="changeStreams"><see cref="IReadModelChangeStreams"/> for observing collections.</param>
    /// <param name="logger"><see cref="ILogger{TCategoryName}"/> for logging.</param>
    /// <param name="writes"><see cref="ISinkWrites"/> executing the data writes.</param>
    public Sink(
        ReadModelDefinition readModel,
        IMongoDBConverter converter,
        ISinkCollections collections,
        IChangesetConverter changesetConverter,
        IExpandoObjectConverter expandoObjectConverter,
        IReadModelChangeStreams changeStreams,
        ILogger<Sink> logger,
        ISinkWrites writes)
        : this(readModel, converter, collections, changesetConverter, expandoObjectConverter, changeStreams, logger, writes, new StorageAuthorizationDiagnostics(NullLogger<StorageAuthorizationDiagnostics>.Instance))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Sink"/> class writing without a fence.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> the sink is for.</param>
    /// <param name="converter"><see cref="IMongoDBConverter"/> for dealing with conversion.</param>
    /// <param name="collections">Provider for <see cref="ISinkCollections"/> to use.</param>
    /// <param name="changesetConverter">Provider for <see cref="IChangesetConverter"/> for converting changesets.</param>
    /// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between documents and <see cref="ExpandoObject"/>.</param>
    /// <param name="changeStreams"><see cref="IReadModelChangeStreams"/> for observing the collections of the read model.</param>
    /// <param name="logger"><see cref="ILogger{TCategoryName}"/> for logging.</param>
    public Sink(
        ReadModelDefinition readModel,
        IMongoDBConverter converter,
        ISinkCollections collections,
        IChangesetConverter changesetConverter,
        IExpandoObjectConverter expandoObjectConverter,
        IReadModelChangeStreams changeStreams,
        ILogger<Sink> logger)
        : this(readModel, converter, collections, changesetConverter, expandoObjectConverter, changeStreams, logger, UnfencedSinkWrites.Instance)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Sink"/> class without a logger.
    /// </summary>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> the sink is for.</param>
    /// <param name="converter"><see cref="IMongoDBConverter"/> for dealing with conversion.</param>
    /// <param name="collections">Provider for <see cref="ISinkCollections"/> to use.</param>
    /// <param name="changesetConverter">Provider for <see cref="IChangesetConverter"/> for converting changesets.</param>
    /// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> for converting between documents and <see cref="ExpandoObject"/>.</param>
    /// <param name="changeStreams"><see cref="IReadModelChangeStreams"/> for observing the collections of the read model.</param>
    /// <remarks>
    /// Retained so a caller written against the previous constructor keeps compiling; it forgoes the diagnostics
    /// naming the MongoDB errors behind a failed bulk write.
    /// </remarks>
    public Sink(
        ReadModelDefinition readModel,
        IMongoDBConverter converter,
        ISinkCollections collections,
        IChangesetConverter changesetConverter,
        IExpandoObjectConverter expandoObjectConverter,
        IReadModelChangeStreams changeStreams)
        : this(readModel, converter, collections, changesetConverter, expandoObjectConverter, changeStreams, NullLogger<Sink>.Instance)
    {
    }

    const int IndexOptionsConflict = 85;
    const int IndexKeySpecsConflict = 86;
    const int MaxBulkOperations = 1000;
    const int MaxPrimaryReadAttempts = 3;

    /// <summary>
    /// Maximum size in bytes for a bulk write operation.
    /// MongoDB's limit for bulk operations is 48MB, individual documents are limited to 16MB.
    /// </summary>
    const int MaxBulkSizeInBytes = 48 * 1024 * 1024;

    readonly SinkTimeMode _fixedMode = new(converter, expandoObjectConverter, changesetConverter, writes);
    readonly Lock _bulkLock = new();
    readonly CancellationTokenSource _bulkCancellation = new();
    readonly List<WriteModel<BsonDocument>> _bulkOperations = [];
    readonly HashSet<BsonValue> _bulkDestinations = [];
    readonly List<BulkBatch> _inFlight = [];
    readonly Dictionary<BulkBatch, BulkOutcome> _unreportedBulkOutcomes = [];
    readonly Dictionary<int, BulkOperationMetadata> _bulkOperationMetadata = [];
    readonly ConcurrentDictionary<string, Key> _prefetchedCacheKeys = new();
    readonly ConcurrentDictionary<string, ExpandoObject> _bulkStateCache = new();
    readonly ConcurrentDictionary<string, Key> _bulkKeysByCacheKey = new();
    readonly BulkStateCacheUsage _bulkCacheUsage = new();
    readonly BulkStateCacheMetrics? _bulkCacheMetrics;

    /// <summary>
    /// Highest event sequence number known to be applied to each document while a bulk window is open.
    /// </summary>
    /// <remarks>
    /// Bulk mode answers <see cref="FindOrDefault(Key)"/> from <see cref="_bulkStateCache"/>, so a guarded write that
    /// the server rejects must not leave its recomputed state in that cache — the next event for the same key
    /// would read the doubled state and persist it. Seeded from the document the first uncached
    /// <see cref="FindOrDefault(Key)"/> reads (no extra round trip) and advanced by every write queued in the window,
    /// so an already applied event is recognized before its state is cached at all.
    /// </remarks>
    readonly ConcurrentDictionary<string, ulong> _bulkWatermarks = new();

    /// <summary>
    /// Documents whose delete is queued in the open bulk window but has not reached the server yet.
    /// </summary>
    /// <remarks>
    /// The server still holds such a document, so an uncached <see cref="FindOrDefault(Key)"/> would report it as
    /// present and the caller would treat the next event as an update of a live instance. On a document whose
    /// write is guarded that is fatal: a guarded write never inserts, so the queued delete runs first and the
    /// re-creating update matches nothing, losing the read model. Reporting the document as already gone restores
    /// the unguarded, upserting write that re-creates it — and incidentally stops the caller merging onto state
    /// that a queued delete has logically discarded.
    /// </remarks>
    readonly ConcurrentDictionary<string, long> _bulkPendingDeletes = new();
    readonly ConcurrentDictionary<SinkTimeMode, SinkMultiDocumentWrites> _directWrites = new();
    long _pendingDeleteVersion;

    /// <summary>
    /// The mode of the operations waiting in the bulk queue. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    SinkTimeMode? _queuedMode;

    /// <summary>
    /// The format of the mode the bulk caches belong to. Changed under <see cref="_bulkLock"/> once nothing is queued or in flight.
    /// </summary>
    volatile TimeOfDayFormat _stateMode = converter.TimeOfDayFormat;
    SinkPagePrefetch _pagePrefetch = new(converter);
    BulkStateChildIndex _bulkChildIndex = new(converter.TimeOfDayFormat);
    int _currentBulkSize;
    volatile bool _isBulkMode;
    volatile CollectionState? _primaryState;
    BulkWindowId? _bulkWindowId;
    bool _bulkWindowIsReplay;
    bool _bulkWindowHasFailedWrites;

    /// <summary>Owners of failed writes in the current window; null represents an unnamed write. Guarded by the bulk lock.</summary>
    readonly HashSet<ProjectionId?> _windowFailureOwners = [];

    /// <summary>
    /// Completes when a bulk window transition finishes; set while the window is opening or closing.
    /// </summary>
    /// <remarks>
    /// Guarded by <see cref="_bulkLock"/>. While it is set, no write is admitted into the window: a write accepted after
    /// the final flush had taken its snapshot would otherwise be cleared without ever being written (#4598). Such a write
    /// waits for the closing to finish and is then written directly, after the flushed batch, so it cannot overtake it.
    /// </remarks>
    TaskCompletionSource<bool>? _closing;

    /// <summary>
    /// Whether new writes must await the window transition. Guarded by <see cref="_bulkLock"/>.
    /// </summary>
    bool _transitionClosesAdmission;

    /// <inheritdoc/>
    public SinkTypeId TypeId => WellKnownSinkTypes.MongoDB;

    /// <inheritdoc/>
    public bool KeepsTimeOfDayAsText => CurrentMode.Format == TimeOfDayFormat.Text;

    /// <inheritdoc/>
    /// <remarks>
    /// Writing a <see cref="DateTime"/> converts it to UTC, taking one without a kind as local time, and it is read back as UTC.
    /// </remarks>
    public long KeptTime(object time) => time is DateTime dateTime
        ? new BsonDateTime(dateTime).MillisecondsSinceEpoch
        : BulkStateValueMatch.Kept(time, CurrentMode.Format);

    /// <inheritdoc/>
    public Task EnsureProvenance() => collections.EnsureProvenance();

    /// <inheritdoc/>
    public bool IsInBulkMode => _isBulkMode || _bulkWindowId is not null;

    /// <summary>Gets the choice of time mode from the format of the container. Without it the constructor's collaborators are used.</summary>
    internal SinkTimeModes? TimeModes { get; init; }

    /// <summary>Gets how long a new window waits for earlier batches before it gives up.</summary>
    internal TimeSpan BulkWindowWaitTimeout { get; init; } = TimeSpan.FromSeconds(20);

    /// <summary>Registers this sink with the shared bulk cache gauges on creation.</summary>
    internal BulkStateCacheMetrics? BulkCacheMetrics
    {
        init
        {
            _bulkCacheMetrics = value;
            _bulkCacheMetrics?.Register(this, _bulkCacheUsage);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _bulkCacheMetrics?.Unregister(this);
        _bulkCancellation.Dispose();
    }

    /// <summary>
    /// Prefetches one page of read-model keys into the open bulk window. Does nothing outside bulk mode.
    /// </summary>
    /// <param name="keys">The page's root keys.</param>
    /// <returns>A task representing the read-only prefetch.</returns>
    public async Task PrefetchPage(IEnumerable<Key> keys)
    {
        if (!_isBulkMode) return;
        var timeMode = await CaptureMode();
        ClearPrefetchPage();
        SinkPagePrefetch prefetch;
        lock (_bulkLock)
        {
            // Another operation switched the format: a prefetch of that one must not learn misses from keys of this one.
            if (timeMode.Format != _stateMode) return;
            prefetch = _pagePrefetch;
        }

        await prefetch.Prefetch(Collection, keys, (key, instance) => SeedPrefetchedState(key, instance, timeMode));
    }

    /// <summary>
    /// Discards the page's misses and untouched prefetched hits, preserving pending bulk state.
    /// </summary>
    public void ClearPrefetchPage()
    {
        lock (_bulkLock)
        {
            var prefetched = _prefetchedCacheKeys.ToArray();
            _prefetchedCacheKeys.Clear();
            _pagePrefetch.Clear();
            foreach (var (cacheKey, _) in prefetched)
            {
                if (!_bulkPendingDeletes.ContainsKey(cacheKey)) EvictBulkState(cacheKey);
            }
        }
    }

    void SeedPrefetchedState(Key key, BsonDocument instance, SinkTimeMode timeMode)
    {
        var cacheKey = SinkCacheKey.For(timeMode.Converter.ToBsonValue(key));
        lock (_bulkLock)
        {
            if (timeMode.Format != _stateMode || _bulkPendingDeletes.ContainsKey(cacheKey))
            {
                return;
            }

            var state = timeMode.ExpandoObjectConverter.ToExpandoObject(instance, readModel.GetSchemaForLatestGeneration());
            if (_bulkStateCache.TryAdd(cacheKey, state))
            {
                RecordBulkState(cacheKey, key, state);
                _prefetchedCacheKeys[cacheKey] = key;
                SeedBulkWatermark(key, instance, timeMode);
            }
        }
    }

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindOrDefault(Key key) => await FindOrDefaultUsing(key, await CaptureMode());

    async Task<ExpandoObject?> FindOrDefaultUsing(Key key, SinkTimeMode timeMode)
    {
        await SettleGuardedBulkReads();
        TrackDocumentRead(SinkCacheKey.For(timeMode.Converter.ToBsonValue(key)));
        if (_isBulkMode && readModel.GetSchemaForLatestGeneration().HasSchemaMetadata())
        {
            // CurrentState is the plaintext projection fold, not the protected document written by the changeset.
            // Parent notifications must read the stored protection and subject lineage, even inside a bulk window.
            await DrainBulk();
        }
        else if (_isBulkMode && TryAnswerFromBulk(key, timeMode, out var bulkAnswer))
        {
            return bulkAnswer;
        }

        var collection = Collection;

        using var result = await collection.FindAsync(FilterForKey(key, timeMode));
        var instance = result.SingleOrDefault();
        if (instance != default)
        {
            SeedBulkWatermark(key, instance, timeMode);
            return timeMode.ExpandoObjectConverter.ToExpandoObject(instance, readModel.GetSchemaForLatestGeneration());
        }

        return default;
    }

    /// <inheritdoc/>
    /// <exception cref="ReadModelPrimaryIsChanging">Promotion prevents a reliable answer; the caller can retry.</exception>
    public async Task<ExpandoObject?> FindInPrimaryOrDefault(Key key)
    {
        var timeMode = await CapturePrimaryMode();
        return await WithPrimaryRetry(async () =>
        {
            var documents = await ReadPrimary(FilterForKey(key, timeMode), 0);
            var instance = documents.SingleOrDefault();
            return instance is null ? null : timeMode.ExpandoObjectConverter.ToExpandoObject(instance, readModel.GetSchemaForLatestGeneration());
        });
    }

    async Task<T> WithPrimaryRetry<T>(Func<Task<T>> read)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                return await read();
            }
            catch (ReadModelPrimaryIsChanging)
            {
                _primaryState = null;
                if (attempt == MaxPrimaryReadAttempts - 1)
                {
                    logger.PrimaryReadAttemptsExhausted(readModel.Identifier, readModel.ContainerName, collections.PromotingCollectionName, MaxPrimaryReadAttempts);
                    throw;
                }

                await Task.Delay(attempt == 0 ? 20 : 50);
            }
        }
    }

    async Task<IReadOnlyList<BsonDocument>> ReadPrimary(FilterDefinition<BsonDocument> filter, int limit)
    {
        var collection = collections.GetCollection(readModel.ContainerName);

        // A hit under the primary name is complete even after a rename. Keep its identity for misses,
        // which must still detect a primary created, removed or replaced while the read was in flight.
        var before = _primaryState ??= await GetPrimaryState(collection.Database);

        using var result = await collection.FindAsync(filter, new FindOptions<BsonDocument, BsonDocument> { Limit = limit == 0 ? null : limit });
        var documents = await result.ToListAsync();
        if (documents.Count > 0)
        {
            return documents;
        }

        var after = await GetPrimaryState(collection.Database);
        if (after.PrimaryExists != before.PrimaryExists || after.PrimaryId != before.PrimaryId)
        {
            throw new ReadModelPrimaryIsChanging(readModel.ContainerName);
        }

        return [];
    }

    async Task<CollectionState> GetPrimaryState(IMongoDatabase database)
    {
        var state = await GetCollectionState(database, readModel.ContainerName, CancellationToken.None);
        if (state.IsPromotionInProgress)
        {
            logger.PrimaryReadDuringPromotion(readModel.Identifier, readModel.ContainerName, collections.PromotingCollectionName);
            throw new ReadModelPrimaryIsChanging(readModel.ContainerName);
        }

        return state;
    }

    bool TryAnswerFromBulk(Key key, SinkTimeMode timeMode, out ExpandoObject? answer)
    {
        var cacheKey = SinkCacheKey.For(timeMode.Converter.ToBsonValue(key));
        if (_bulkStateCache.TryGetValue(cacheKey, out var cachedState))
        {
            _bulkChildIndex.MarkDirty(cacheKey);
            answer = cachedState;
            return true;
        }

        answer = default;
        return _bulkPendingDeletes.ContainsKey(cacheKey) || _pagePrefetch.IsKnownMiss(cacheKey);
    }

    void SeedBulkWatermark(Key key, BsonDocument instance, SinkTimeMode timeMode)
    {
        if (!_isBulkMode)
        {
            return;
        }

        if (instance.TryGetValue(WellKnownProperties.LastHandledEventSequenceNumber, out var watermark) && watermark.IsNumeric)
        {
            var cacheKey = SinkCacheKey.For(timeMode.Converter.ToBsonValue(key));
            lock (_bulkLock)
            {
                // A position read through another format must not let a write be skipped in this one.
                if (timeMode.Format == _stateMode) RecordBulkWatermark(cacheKey, (ulong)watermark.ToInt64());
            }
        }
    }

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChanges(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber) =>
        ApplyChanges(key, changeset, eventSequenceNumber, SinkWriteMode.Always);

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> ApplyChanges(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode) => (await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode)).FailedPartitions;

    /// <inheritdoc/>
    public Task<SinkWriteResult> ApplyChangesWithResult(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode)
    {
        // A buffered write answers before the bulk executes, so a rejection decided by the server cannot be reported
        // on it. When the window does not know the key's watermark yet, send the guarded write immediately instead:
        // the server's zero-match is then reported as superseded. This costs one bulk flush for that write; once it
        // is applied its watermark is cached and later writes for the key buffer again.
        //
        // An exactly-once write is made on its own, in a transaction, so what the window holds is written first and it is never buffered.
        return IsGuardedWithUnknownWatermark(key, eventSequenceNumber, mode) || (mode == SinkWriteMode.ExactlyOnce && _isBulkMode)
            ? ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)
            : ApplyChangesCore(key, changeset, eventSequenceNumber, mode);
    }

    /// <summary>
    /// Get where a retry starts. The reducer puts the first event of the fold in Incoming and advances the document watermark to the last.
    /// </summary>
    /// <param name="changeset">The changeset that was not written.</param>
    /// <param name="watermark">The watermark the write would have stored.</param>
    /// <returns>The sequence number a retry starts at.</returns>
    EventSequenceNumber RetryStartFor(IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber watermark) =>
        readModel.ObserverType == ReadModelObserverType.Reducer && changeset.Incoming is { } first
            ? first.Context.SequenceNumber
            : watermark;

    bool IsGuardedWithUnknownWatermark(Key key, EventSequenceNumber eventSequenceNumber, SinkWriteMode mode) =>
        _isBulkMode &&
        !writes.IsInBatch &&
        mode == SinkWriteMode.OnlyWhenAdvancingWatermark &&
        eventSequenceNumber.IsActualValue &&
        !_bulkWatermarks.ContainsKey(SinkCacheKey.For(CurrentMode.Converter.ToBsonValue(key)));

    /// <inheritdoc/>
    public async Task<IEnumerable<FailedPartition>> ApplyChangesImmediately(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode) => (await ApplyChangesImmediatelyWithResult(key, changeset, eventSequenceNumber, mode)).FailedPartitions;

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesImmediatelyWithResult(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode)
    {
        if (!_isBulkMode)
        {
            return await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);
        }

        var partition = PartitionFor(key, changeset);
        var drain = await DrainBulk();
        var drainedBatches = new HashSet<BulkBatch>(drain.Batches);
        var ownFailures = drain.Batches.SelectMany(batch => batch.FailuresOf(partition)).ToArray();
        if (ownFailures.Length > 0)
        {
            // The observer replays a failed partition from its earliest failed event, so this event comes again.
            // Writing it now would apply it twice.
            var otherFailures = TakeBulkFailures(drainedBatches).Where(failure => failure.EventSourceId != partition);
            return SinkWriteResult.Applied([.. otherFailures, FailureOfSkippedWrite(ownFailures, changeset, RetryStartFor(changeset, eventSequenceNumber))]);
        }

        var captured = new StrongBox<SinkTimeMode>();
        SinkWriteResult result;
        try
        {
            result = await ApplyChangesCore(key, changeset, eventSequenceNumber, mode, drainedBatches, captured);
        }
        catch (MongoWriteException exception) when (exception.WriteError is not null && exception.WriteConcernError is null)
        {
            EvictBulkState(key, captured.Value ?? CurrentMode);
            var error = exception.WriteError;
            result = SinkWriteResult.Applied([new FailedPartition(partition, RetryStartFor(changeset, eventSequenceNumber)) { Reason = $"MongoDB write error {error.Code} ({error.Category}): {error.Message}" }]);
        }

        // Claim only on a returning path. Exceptional exits leave the drained outcomes
        // in the ledger for the next drain or EndBulk.
        return result with { FailedPartitions = TakeBulkFailures(drainedBatches).Concat(result.FailedPartitions).ToArray() };
    }

    async Task<SinkWriteResult> ApplyChangesCore(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode,
        HashSet<BulkBatch>? drainedBatches = null,
        StrongBox<SinkTimeMode>? captured = null,
        QueuedEvent? sinkEvent = null)
    {
        _bulkCancellation.Token.ThrowIfCancellationRequested();
        await WaitForWindowAdmission();
        var timeMode = await CaptureMode();
        captured?.Value = timeMode;
        var partition = sinkEvent?.Partition ?? PartitionFor(key, changeset);
        var retryStart = sinkEvent?.Position ?? RetryStartFor(changeset, eventSequenceNumber);
        var options = new SinkWriteOptions(timeMode, await ResolveExactlyOnce(changeset, eventSequenceNumber, mode), retryStart, drainedBatches, partition, Event: sinkEvent);

        // Decided once: the window can stop queueing while the write is planned, and the write then still has to wait for what was queued before it.
        options = options with { Queues = CanBuffer(options) };
        await SettleBeforeDirectWrite(sinkEvent, options.Mode is SinkWriteMode.FencedGlobal or SinkWriteMode.ExactlyOnce || WriteDirectlyInOneBatch(changeset, options));
        if (options.Mode == SinkWriteMode.FencedGlobal)
        {
            return SinkWriteResult.Applied(await ApplyFencedGlobal(key, changeset, eventSequenceNumber, timeMode));
        }

        if (options.Mode == SinkWriteMode.ExactlyOnce)
        {
            return await ApplyExactlyOnce(key, changeset, eventSequenceNumber, options);
        }

        var plan = PlanWrite(key, changeset, timeMode);

        if (changeset.HasBeenRemoved())
        {
            var removalFilter = options.Mode == SinkWriteMode.GuardedUpsert
                ? Builders<BsonDocument>.Filter.And(plan.Filter, BelowWatermark(eventSequenceNumber, timeMode))
                : plan.Filter;
            return SinkWriteResult.Applied(await ApplyRemoval(key, removalFilter, options));
        }

        // Existing conditional updates never insert. GuardedUpsert also admits an absent instance;
        // a duplicate primary key from its guarded filter is a watermark no-op, including in ordered bulk writes.
        var guardedPlan = GuardWithWatermark(plan, key, options.Mode, eventSequenceNumber, timeMode);
        if (guardedPlan is null)
        {
            return options.Mode == SinkWriteMode.OnlyWhenAdvancingWatermark ? SinkWriteResult.Superseded : SinkWriteResult.Applied([]);
        }

        // A dropped join flush reports every partition of its batch, not just this writer's, and the write still runs.
        // Its outcome is claimed only on a returning path: an exception leaves it in the ledger for the next drain or EndBulk.
        InvalidatePrefetchBeforeJoin(changeset, timeMode);
        var joinBatch = await FlushBeforeJoin(changeset, options);
        var result = await WriteTranslatingFailures(key, changeset, eventSequenceNumber, guardedPlan, options);
        return joinBatch is null ? result : result with { FailedPartitions = TakeBulkFailures([joinBatch]).Concat(result.FailedPartitions).ToArray() };
    }

    async Task<SinkWriteResult> WriteTranslatingFailures(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        WritePlan guardedPlan,
        SinkWriteOptions options)
    {
        if (options.Queues && !_isBulkMode)
        {
            // The window stopped queueing since the write was planned. Everything of it now goes directly, in one batch, after what is still queued.
            await SettleBeforeDirectWrite(options.Event, writesDirectly: true);
            options = options with { Queues = false };
        }

        try
        {
            return WriteDirectlyInOneBatch(changeset, options)
                ? await writes.InBatch(() => WriteAfterJoin(key, changeset, eventSequenceNumber, guardedPlan, options))
                : await WriteAfterJoin(key, changeset, eventSequenceNumber, guardedPlan, options);
        }
        catch (MongoWriteException exception) when (options.Mode == SinkWriteMode.GuardedUpsert && IsDuplicateId(exception))
        {
            EvictBulkState(key, options.TimeMode);
            return SinkWriteResult.Applied([]);
        }
        catch (NonIdempotentWriteCannotBeSplit error)
        {
            var partition = options.PartitionOr(key);
            logger.RefusedOversizedChangesetSplit(readModel.Identifier, key.ToString(), partition.ToString(), error.Collection, error.MaxBatchSize, string.Join(", ", error.Operations));
            throw new OversizedChangesetCannotBeSplit(readModel.Identifier, key, partition, error);
        }
    }

    /// <summary>
    /// Checks whether the writes of a changeset bypass the bulk window and so run as one batch.
    /// </summary>
    /// <remarks>
    /// The direct writes of one changeset (joins, child removals, legacy null repairs and the main write) are one fenced batch, so a
    /// revoked owner commits all or none of them. A changeset whose writes are buffered is fenced by the bulk flush instead.
    /// </remarks>
    /// <param name="changeset">The changeset to write.</param>
    /// <param name="options">The <see cref="SinkWriteOptions"/> of the write.</param>
    /// <returns>True if the writes run as one batch.</returns>
    bool WriteDirectlyInOneBatch(IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteOptions options) =>
        !options.Queues || changeset.HasJoined();

    /// <summary>
    /// Checks whether an operation of a write is offered to the queue. <see cref="AddToBulk"/> has the last word: when the window has
    /// stopped queueing it waits for what was queued before, checks that the event stands, and lets the caller write directly.
    /// </summary>
    /// <param name="options">The <see cref="SinkWriteOptions"/> of the write.</param>
    /// <returns>True if the operation is offered to the queue.</returns>
    bool MayQueue(SinkWriteOptions options) => options.Queues && !writes.IsInBatch;

    /// <summary>
    /// Checks whether a write may be buffered; inside a fenced batch nothing is, as it would be flushed outside the batch's transaction.
    /// </summary>
    /// <param name="options">The <see cref="SinkWriteOptions"/> of the write.</param>
    /// <returns>True if the write may be buffered.</returns>
    bool CanBuffer(SinkWriteOptions options) => options.CanBuffer(_isBulkMode) && !writes.IsInBatch;

    static Key PartitionFor(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset) =>
        changeset.Incoming is { } incoming ? (Key)incoming.Context.EventSourceId : key;

    /// <summary>
    /// Gets the failure to report for a write that was skipped because its partition has failed. It is reported even when
    /// the same failure has been handed out already: a writer that is told nothing takes the skipped write for written.
    /// </summary>
    /// <remarks>
    /// The observer counts a failure that is reported twice as two attempts. The partition then waits one step longer for its
    /// retry and reaches its retry limit one attempt earlier, which is better than losing the failure.
    /// </remarks>
    /// <param name="failures">The failures of the partition.</param>
    /// <param name="changeset">The changeset that was not written.</param>
    /// <param name="retryStart">The first event the write covers: the event being handled, or the first one a reducer folded.</param>
    /// <returns>The <see cref="FailedPartition"/> to report.</returns>
    static FailedPartition FailureOfSkippedWrite(FailedPartition[] failures, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber retryStart)
    {
        var earliest = failures.MinBy(failure => failure.EventSequenceNumber.Value)!;

        // The partition has to be retried from the skipped event when that comes first. A waiting change is saved by a later event,
        // of another partition or its own. Its partition has handled the events in between, so it is not taken further back.
        var isChangeOfTheEvent = changeset.Incoming is not { } incoming || incoming.Context.SequenceNumber == retryStart;
        return earliest with
        {
            EventSequenceNumber = isChangeOfTheEvent && retryStart < earliest.EventSequenceNumber ? retryStart : earliest.EventSequenceNumber,
            OutcomeUnknown = failures.Any(failure => failure.OutcomeUnknown)
        };
    }

    void InvalidatePrefetchBeforeJoin(IChangeset<AppendedEvent, ExpandoObject> changeset, SinkTimeMode timeMode)
    {
        if (changeset.HasJoined()) DirectWritesFor(timeMode).BeforeWrite();
    }

    async Task<SinkWriteResult> WriteAfterJoin(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        WritePlan plan,
        SinkWriteOptions options)
    {
        if (changeset.HasJoined() && options.TimeMode.ChangesetConverter is IChangesetConverterWithDirectWrites orderedConverter)
        {
            return SinkWriteResult.Applied(await WriteInOrder(changeset, orderedConverter, new OrderedWrite(key, eventSequenceNumber, plan, options)));
        }

        UpdateDefinitionAndArrayFilters converted;
        if (options.TimeMode.ChangesetConverter is IChangesetConverterWithDirectWrites converterWithDirectWrites)
        {
            converted = await converterWithDirectWrites.ToUpdateDefinition(key, changeset, eventSequenceNumber, DirectWritesFor(options.TimeMode));
        }
        else
        {
            // Alternate converters cannot expose their affected keys; do not retain read-only prefetch across them.
            DirectWritesFor(options.TimeMode).BeforeWrite();
            converted = await options.TimeMode.ChangesetConverter.ToUpdateDefinition(key, changeset, eventSequenceNumber);
        }

        await RemoveChildrenFromAll(changeset, options.TimeMode);

        // ChangesetConverter has already executed the correctly filtered UpdateMany for the root join.
        // Any remaining direct root PropertiesChanged have no single _id target, so issuing the follow-up
        // UpdateOne would pick an arbitrary document (Filter.Empty) and corrupt it.
        if (!converted.hasChanges || plan.ShouldSuppressRootUpdateAfterRootLevelJoin)
        {
            return SinkWriteResult.Applied([]);
        }

        var write = ScopeToExistingArrays(new UpdateWrite(key, eventSequenceNumber, converted, plan.Filter, plan.IsUpsert));
        if (!plan.UsesJoinTargetsOnlyFilter)
        {
            await UnsetNullParents(write, options);
        }

        var (failures, result) = await WriteUpdate(write, changeset, options);
        return IsSupersededWrite(options.Mode, plan, eventSequenceNumber, result) ? SinkWriteResult.Superseded : SinkWriteResult.Applied(failures);
    }

    static bool IsSupersededWrite(SinkWriteMode mode, WritePlan plan, EventSequenceNumber eventSequenceNumber, UpdateResult? result) =>
        mode == SinkWriteMode.OnlyWhenAdvancingWatermark &&
        IsGuardedWrite(mode, plan, eventSequenceNumber) &&
        result is { IsAcknowledged: true, MatchedCount: 0 };

    async Task<BulkBatch?> FlushBeforeJoin(IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteOptions options)
    {
        // Settle pending writes before a join reads committed data, including writes already detached from the queue.
        if (!changeset.HasJoined())
        {
            return null;
        }

        var drain = await DrainBulk();
        EvictDrainedCache(drain.Batches);
        if (options.Event is { } sinkEvent)
        {
            lock (_bulkLock) sinkEvent.Settled.UnionWith(drain.Batches);
            await SettleBeforeDirectWrite(sinkEvent, writesDirectly: true);
            return null;
        }

        if (options.DrainedBatches is { } drainedBatches)
        {
            drainedBatches.UnionWith(drain.Batches);
            return null;
        }

        // Report only the batch this unnamed write detached; other outcomes stay in the ledger.
        return drain.Queued;
    }

    WritePlan? GuardWithWatermark(WritePlan plan, Key key, SinkWriteMode mode, EventSequenceNumber eventSequenceNumber, SinkTimeMode timeMode)
    {
        if (!IsGuardedWrite(mode, plan, eventSequenceNumber))
        {
            return plan;
        }

        if (IsAlreadyApplied(key, eventSequenceNumber, timeMode))
        {
            return null;
        }

        return plan with { Filter = Builders<BsonDocument>.Filter.And(plan.Filter, BelowWatermark(eventSequenceNumber, timeMode)), IsUpsert = mode == SinkWriteMode.GuardedUpsert && plan.IsUpsert };
    }

    static bool IsGuardedWrite(SinkWriteMode mode, WritePlan plan, EventSequenceNumber eventSequenceNumber) =>
        mode is SinkWriteMode.OnlyWhenAdvancingWatermark or SinkWriteMode.GuardedUpsert && !plan.UsesJoinTargetsOnlyFilter && eventSequenceNumber.IsActualValue;

    WritePlan PlanWrite(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, SinkTimeMode timeMode)
    {
        var hasDirectKeyScopedChanges = changeset.Changes.Any(IsDirectKeyScopedChange);
        var hasConstructiveChanges = changeset.Changes.Any(IsConstructiveChange);

        // When the event was consumed by a Join (Children Join<TEvent>) AND the only direct
        // key-scoped changes are PropertiesChanged (no ChildAdded / ChildRemoved that would
        // legitimately construct a document at this key), the upsert keyed on the join value
        // would create a phantom document. The classic case: a Group projection with
        // FromEvery.Set(LastUpdated) + Children.Join<UserCreated>. When UserCreated arrives
        // for a UserId that no Group has, the FromEvery PropertiesChanged would otherwise
        // upsert a phantom Group keyed on UserId. Use the join-targets-only filter (Empty)
        // in this case so only existing documents are updated.
        var hasJoined = changeset.HasJoined();
        var hasActualRootLevelJoin = HasActualRootLevelJoin(changeset.Changes);
        var hasKeyedFrom = changeset.Changes.OfType<Joined>().Any(joined => joined.HasKeyedFrom);

        // A From and a Join can consume the same event. Only a From owns the direct keyed write;
        // a join-only event's direct properties have no safe _id target and must still be suppressed.
        var onlyPropertyUpdatesAlongsideJoin = hasJoined && hasDirectKeyScopedChanges && !hasConstructiveChanges && !hasKeyedFrom;
        var shouldSuppressRootUpdateAfterRootLevelJoin = hasActualRootLevelJoin && onlyPropertyUpdatesAlongsideJoin;

        // Compute the _id filter value only when the document is actually keyed by _id. For a join whose
        // target documents are matched by the join column (the Empty filter below), the resolved key carries
        // the JOIN VALUE — which for a differently-typed read model key (e.g. a string organization number
        // against a Guid-keyed model) cannot be converted to the _id type and throws "Unrecognized Guid
        // format", freezing the partition — even though that value is never used to key a document here.
        var usesJoinTargetsOnlyFilter = (hasJoined && !hasDirectKeyScopedChanges) || onlyPropertyUpdatesAlongsideJoin;
        var filter = usesJoinTargetsOnlyFilter
            ? FilterDefinition<BsonDocument>.Empty
            : FilterForKey(key, timeMode);

        // A ROOT-level join (no array indexers) never CONSTRUCTS a root document — it only enriches an
        // existing root matched by the join column; the root's own key is set by its From/[FromEvent] source.
        // Upserting on the resolved key for a root join would materialize a phantom root keyed by the JOIN
        // VALUE, which for a differently-typed read model key (e.g. a string organization number against a
        // Guid-keyed model) is stored with a string _id and freezes the partition the moment a later read
        // coerces it back to the key type ("Unrecognized Guid format"). A CHILD join (has array indexers)
        // still upserts so it can construct the child structure regardless of seed order.
        var isRootLevelJoin = hasJoined && !key.ArrayIndexers.All.Any();

        // Pulling a child from an absent root must not recreate that root. A changeset that also adds a child
        // can still construct it, but a removal without an addition only updates an existing document.
        var onlyRemovesChildren = changeset.Changes.Any(change => change is ChildRemoved) && !changeset.Changes.Any(change => change is ChildAdded);
        var isUpsert = !onlyRemovesChildren && IsUpsertWrite(onlyPropertyUpdatesAlongsideJoin, isRootLevelJoin, hasKeyedFrom);

        return new(filter, isUpsert, usesJoinTargetsOnlyFilter, shouldSuppressRootUpdateAfterRootLevelJoin);
    }

    static FilterDefinition<BsonDocument> FilterForKey(Key key, SinkTimeMode timeMode) => key is FlatCompositeKey flat
        ? FlatCompositeKeyFilter.Create(flat, timeMode.Converter)
        : Builders<BsonDocument>.Filter.Eq("_id", timeMode.Converter.ToBsonValue(key));

    static bool IsUpsertWrite(bool onlyPropertyUpdatesAlongsideJoin, bool isRootLevelJoin, bool hasKeyedFrom) =>
        !onlyPropertyUpdatesAlongsideJoin && (!isRootLevelJoin || hasKeyedFrom);

    async Task<IEnumerable<FailedPartition>> ApplyRemoval(Key key, FilterDefinition<BsonDocument> filter, SinkWriteOptions options)
    {
        if (options.Page is { } page)
        {
            page.Add(new DeleteOneModel<BsonDocument>(filter), key, options.PartitionOr(key), options.RetryStart);
            return [];
        }

        if (MayQueue(options))
        {
            var cacheKey = SinkCacheKey.For(options.TimeMode.Converter.ToBsonValue(key));
            if (await AddToBulk(new DeleteOneModel<BsonDocument>(filter), key, options, () =>
            {
                if (options.Mode == SinkWriteMode.GuardedUpsert)
                {
                    InvalidateGuardedBulkState(key, options.TimeMode);
                }
                else
                {
                    ForgetBulkState(cacheKey);
                }
            }))
            {
                return await FlushBulkIfNeeded(options.Event?.Owner);
            }
        }

        await options.TimeMode.Writes.DeleteOne(Collection, filter);
        if (options.IsImmediate)
        {
            writes.AfterCommit(() => EvictBulkState(key, options.TimeMode));
        }

        return [];
    }

    void EvictBulkState(Key key, SinkTimeMode timeMode) => EvictBulkState(SinkCacheKey.For(timeMode.Converter.ToBsonValue(key)));

    void EvictBulkState(string cacheKey)
    {
        _bulkPendingDeletes.TryRemove(cacheKey, out _);
        EvictBulkCache(cacheKey);
    }

    void EvictBulkCache(string cacheKey)
    {
        lock (_bulkLock)
        {
            _pagePrefetch.Forget(cacheKey);
            _prefetchedCacheKeys.TryRemove(cacheKey, out _);
            _bulkStateCache.TryRemove(cacheKey, out _);
            _bulkChildIndex.Remove(cacheKey);
            _bulkKeysByCacheKey.TryRemove(cacheKey, out _);
            _bulkWatermarks.TryRemove(cacheKey, out _);
            _bulkCacheUsage.Remove(cacheKey);
        }
    }

    void EvictDrainedCache(IEnumerable<BulkBatch> batches)
    {
        lock (_bulkLock)
        {
            foreach (var (timeMode, key) in batches.SelectMany(batch => batch.Metadata.Values.Select(metadata => (batch.TimeMode, metadata.ReadModelKey))).Distinct())
            {
                EvictBulkCache(SinkCacheKey.For(timeMode.Converter.ToBsonValue(key)));
            }
        }
    }

    void ForgetBulkState(string cacheKey)
    {
        EvictBulkState(cacheKey);

        // Marked after the operation is queued, never before: a flush that observes the mark without the
        // operation would clear it while the delete is still pending, which is the failure this prevents.
        _bulkPendingDeletes[cacheKey] = ++_pendingDeleteVersion;
    }

    bool IsAlreadyApplied(Key key, EventSequenceNumber eventSequenceNumber, SinkTimeMode timeMode) =>
        _isBulkMode &&
        _bulkWatermarks.TryGetValue(SinkCacheKey.For(timeMode.Converter.ToBsonValue(key)), out var applied) &&
        applied >= eventSequenceNumber.Value;

    async Task UnsetNullParents(UpdateWrite write, SinkWriteOptions options)
    {
        var (_, _, converted, filter, _) = write;

        // Reads omit BSON nulls, so a missing parent in the initial state can still be
        // present as null in an older document. Unset only that legacy null (not an
        // existing object) before dotted leaf sets. Keep these ordered with the main
        // write in bulk mode, and preserve the watermark guard on redelivery. A repair that is
        // stored while the main write is rejected changes nothing a reader sees: a null and a
        // missing parent read the same, and the watermark is only advanced by the main write.
        var parents = converted.NullParentPaths.Select(path => (Path: path, Filters: (IReadOnlyList<BsonDocumentArrayFilterDefinition<BsonDocument>>)[]))
            .Concat(converted.NullArrayParents.Select(_ => (_.Path, Filters: _.ArrayFilters)))
            .OrderBy(_ => _.Path.Count(ch => ch == '.'));

        foreach (var parent in parents)
        {
            var nullFilter = parent.Filters.Count == 0
                ? Builders<BsonDocument>.Filter.And(filter, Builders<BsonDocument>.Filter.Type(parent.Path, BsonType.Null))
                : filter;
            var unset = Builders<BsonDocument>.Update.Unset(parent.Path);
            var operation = new UpdateOneModel<BsonDocument>(nullFilter, unset) { ArrayFilters = parent.Filters };
            if (!await TryBufferOperation(operation, write, options))
            {
                await options.TimeMode.Writes.UpdateOne(Collection, nullFilter, unset, new UpdateOptions { ArrayFilters = parent.Filters });
            }
        }
    }

    async Task<bool> TryBufferOperation(WriteModel<BsonDocument> operation, UpdateWrite write, SinkWriteOptions options)
    {
        if (options.Page is { } page)
        {
            page.Add(operation, write.Key, options.PartitionOr(write.Key), options.RetryStart);
            return true;
        }

        if (!MayQueue(options))
        {
            return false;
        }

        return await AddToBulk(operation, write.Key, options);
    }

    async Task<(IEnumerable<FailedPartition> Failures, UpdateResult? Result)> WriteUpdate(UpdateWrite write, IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteOptions options)
    {
        if (write.Key is FlatCompositeKey && write.IsUpsert)
        {
            write = write with
            {
                Converted = write.Converted with
                {
                    UpdateDefinition = Builders<BsonDocument>.Update.Combine(write.Converted.UpdateDefinition, Builders<BsonDocument>.Update.SetOnInsert("_id", options.TimeMode.Converter.ToBsonValue(write.Key)))
                }
            };
        }

        if (await TryBufferUpdate(write, changeset, options) is { } failures)
        {
            // A watermark rejection inside the buffered bulk write is still reported as applied.
            return (failures, null);
        }

        var result = await options.TimeMode.Writes.UpdateOne(
            Collection,
            write.Filter,
            write.Converted.UpdateDefinition,
            new UpdateOptions
            {
                IsUpsert = write.IsUpsert,
                ArrayFilters = write.Converted.ArrayFilters
            });
        CacheImmediateWrite(write, changeset, options, result);

        return ([], result);
    }

    async Task<IEnumerable<FailedPartition>?> TryBufferUpdate(UpdateWrite write, IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteOptions options)
    {
        if (options.Page is null && !MayQueue(options))
        {
            return null;
        }

        var updateModel = new UpdateOneModel<BsonDocument>(write.Filter, write.Converted.UpdateDefinition)
        {
            IsUpsert = write.IsUpsert,
            ArrayFilters = write.Converted.ArrayFilters
        };

        if (options.Page is { } page)
        {
            page.Add(updateModel, write.Key, options.PartitionOr(write.Key), options.RetryStart);
            return [];
        }

        var hasJoined = changeset.HasJoined();
        var cacheState = hasJoined || options.Mode == SinkWriteMode.GuardedUpsert ? null : CreateCacheState(write.Key, changeset, write.EventSequenceNumber, options.TimeMode);

        void WhenQueued()
        {
            // Guarded writes may be rejected without failing the batch. Neither their state nor their
            // watermark is a safe answer for another operation in this bulk window.
            if (options.Mode == SinkWriteMode.GuardedUpsert)
            {
                InvalidateGuardedBulkState(write.Key, options.TimeMode);
                if (updateModel.IsUpsert)
                {
                    _guardedBulkUpserts.Add(updateModel);
                }
            }
            else
            {
                cacheState?.Invoke();
            }
        }

        if (await AddToBulk(updateModel, write.Key, options, WhenQueued))
        {
            return hasJoined ? await ExecuteBulk(options.Event?.Owner) : await FlushBulkIfNeeded(options.Event?.Owner);
        }

        return null;
    }

    void CacheImmediateWrite(UpdateWrite write, IChangeset<AppendedEvent, ExpandoObject> changeset, SinkWriteOptions options, UpdateResult result)
    {
        if (!options.IsImmediate)
        {
            return;
        }

        // A guarded update that matched nothing was rejected: the candidate state was never stored, so it must not be cached.
        var rejected = options.Mode == SinkWriteMode.OnlyWhenAdvancingWatermark && result.MatchedCount == 0;
        if (options.Mode == SinkWriteMode.GuardedUpsert || rejected)
        {
            writes.AfterCommit(() => EvictBulkState(write.Key, options.TimeMode));
        }
        else if (_isBulkMode && !changeset.HasJoined())
        {
            writes.AfterCommit(CreateCacheState(write.Key, changeset, write.EventSequenceNumber, options.TimeMode));
        }
    }

    Action CreateCacheState(Key key, IChangeset<AppendedEvent, ExpandoObject> changeset, EventSequenceNumber eventSequenceNumber, SinkTimeMode timeMode)
    {
        var cacheKey = SinkCacheKey.For(timeMode.Converter.ToBsonValue(key));
        return () =>
        {
            lock (_bulkLock)
            {
                // The caches have moved on to another format, so nothing of this write belongs in them.
                if (timeMode.Format != _stateMode) return;

                _prefetchedCacheKeys.TryRemove(cacheKey, out _);
                var state = changeset.CurrentState;
                _bulkStateCache[cacheKey] = state;
                RecordBulkState(cacheKey, key, state);
                _bulkPendingDeletes.TryRemove(cacheKey, out _);
                if (eventSequenceNumber.IsActualValue)
                {
                    RecordBulkWatermark(cacheKey, eventSequenceNumber.Value);
                }
            }
        };
    }

    void RecordBulkState(string cacheKey, Key key, ExpandoObject state)
    {
        _bulkChildIndex.MarkDirty(cacheKey);
        _bulkKeysByCacheKey[cacheKey] = key;
        _bulkCacheUsage.Record(cacheKey, state);
    }

    /// <inheritdoc/>
    public Task BeginBulk() => OpenLiveWindow(resume: false);

    /// <inheritdoc/>
    public Task ResumeBulk() => OpenLiveWindow(resume: true);

    async Task OpenLiveWindow(bool resume)
    {
        var cancellationToken = _bulkCancellation.Token;
        cancellationToken.ThrowIfCancellationRequested();
        var closing = await BeginClosing(closeAdmission: true, cancellationToken);
        try
        {
            bool started;
            lock (_bulkLock)
            {
                cancellationToken.ThrowIfCancellationRequested();
                // A drain must not detach the replay queue after the route has changed.
                if (_bulkWindowIsReplay || collections is SinkCollections { ReplayWasRefused: true })
                {
                    collections.AbandonReplay();
                }

                started = StartBulkWindow(isReplay: false, resume);
            }

            if (started) await WaitForPreviousBatches();
        }
        finally
        {
            ReleaseClosing(closing);
        }
    }

    /// <summary>
    /// Starts a window unless the current window can be resumed. Call it under <see cref="_bulkLock"/>.
    /// </summary>
    /// <param name="isReplay">Whether this window writes a replay.</param>
    /// <param name="resume">Whether the caller is resuming an existing window.</param>
    /// <returns>True if a new window was started.</returns>
    bool StartBulkWindow(bool isReplay, bool resume)
    {
        // Resume preserves queued writes only if this mode still flushes to the same collection.
        if (resume && _bulkWindowId is not null && _bulkWindowIsReplay == isReplay)
        {
            return false;
        }

        var change = OpenBulkWindow(isReplay);
        LogBulkWindowReplacement(change, isReplay);
        ClearBulkState();
        return true;
    }

    BulkWindowChange OpenBulkWindow(bool isReplay)
    {
        var change = new BulkWindowChange(_bulkWindowId, new(Guid.NewGuid()), _bulkOperations.Count, _inFlight.Count);
        DiscardQueuedWrites();
        StopBlockingEventFailures(purge: true);
        if (_bulkWindowIsReplay) StopBlockingUnreportedReplayFailures();
        if (!isReplay) RestoreFailuresCoveredByReplay();
        _isBulkMode = SeedWindowOwners();
        _bulkWindowId = change.Current;
        _bulkWindowIsReplay = isReplay;
        _readsMustSettle |= _inFlight.Count > 0;
        return change;
    }

    /// <summary>
    /// Waits without holding the bulk lock, while the new window is still closed to writes.
    /// </summary>
    async Task WaitForPreviousBatches()
    {
        Task[] submitted;
        lock (_bulkLock)
        {
            submitted = _inFlight.Select(batch => batch.Completion.Task).ToArray();
        }

        try
        {
            await Task.WhenAll(submitted).WaitAsync(BulkWindowWaitTimeout, _bulkCancellation.Token);
            _bulkCancellation.Token.ThrowIfCancellationRequested();
        }
        catch (TimeoutException)
        {
            CloseBulkWindow();
            throw new BulkWindowLost("earlier bulk writes did not settle before the window opened");
        }
        catch (OperationCanceledException)
        {
            CloseBulkWindow();
            throw;
        }

        lock (_bulkLock)
        {
            // Earlier failures still need reporting, but do not belong to this window.
            StopBlockingEventFailures(purge: false);
            _bulkWindowHasFailedWrites = false;
            _windowFailureOwners.Clear();
        }
    }

    void LogBulkWindowReplacement(BulkWindowChange change, bool isReplay)
    {
        if (change.Previous is null)
        {
            return;
        }

        if (change.QueuedOperationCount > 0 || change.InFlightBatchCount > 0)
        {
            logger.OpenBulkWindowReplaced(readModel.Identifier, change.Previous.Value, change.Current.Value, isReplay ? "replay" : "catch-up", change.QueuedOperationCount, change.InFlightBatchCount);
        }
    }

    sealed record BulkWindowChange(BulkWindowId? Previous, BulkWindowId Current, int QueuedOperationCount, int InFlightBatchCount);

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk() => FlushBulkFor(owner: null);

    /// <inheritdoc/>
    public Task<BulkFlushResult> FlushBulk(ProjectionId owner) => FlushBulkFor(owner);

    async Task<BulkFlushResult> FlushBulkFor(ProjectionId? owner)
    {
        BulkWindowId? windowId;
        lock (_bulkLock)
        {
            windowId = _bulkWindowId;
        }

        var drain = await DrainBulk();
        lock (_bulkLock)
        {
            // Never confirm a window that was replaced or closed while its writes were draining.
            if (windowId != _bulkWindowId)
            {
                throw new BulkWindowLost(_bulkWindowId is null
                    ? $"window '{windowId?.Value.ToString() ?? "none"}' was closed while its writes were draining"
                    : $"window '{windowId?.Value.ToString() ?? "none"}' was replaced by window '{_bulkWindowId.Value}' while its writes were draining");
            }

            var failures = TakeBulkFailures(drain.Batches, owner: owner);

            // Claiming an outcome is not proof that its failed partitions have been recorded durably.
            // Keep the window tainted for its lifetime, independently of exclusive failure reporting.
            if (_bulkWindowHasFailedWrites && failures.Count == 0 &&
                (owner is null || _windowFailureOwners.Contains(owner) || _windowFailureOwners.Contains(null)))
            {
                throw new BulkWindowHasFailedWrites();
            }

            return new(windowId, failures);
        }
    }

    void ClearBulkOperations()
    {
        _bulkOperations.Clear();
        _bulkDestinations.Clear();
        _bulkOperationMetadata.Clear();
        _guardedBulkUpserts.Clear();
        _currentBulkSize = 0;
    }

    void ClearBulkState()
    {
        lock (_bulkLock)
        {
            ClearPrefetchPage();
            _bulkHasGuardedWrites = false;
            _bulkStateCache.Clear();
            _bulkChildIndex.Clear();
            _bulkKeysByCacheKey.Clear();
            _bulkWatermarks.Clear();
            _bulkPendingDeletes.Clear();
            _bulkCacheUsage.Clear();
        }
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Admission to the window closes first, so the final flush holds every write that was accepted into it and the
    /// closing finishes however many writers keep arriving. A write arriving while the window closes waits for it to
    /// finish and is then written directly, after the flushed batch.
    /// </remarks>
    public Task<IEnumerable<FailedPartition>> EndBulk() => EndBulk(isShutdown: false, throwOnFinalFlushError: false);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(CancellationToken cancellationToken) => EndBulk(isShutdown: true, throwOnFinalFlushError: false, cancellationToken: cancellationToken);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner) => EndBulk(isShutdown: false, throwOnFinalFlushError: false, owner: owner);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk(ProjectionId owner, CancellationToken cancellationToken) =>
        EndBulk(isShutdown: true, throwOnFinalFlushError: false, cancellationToken: cancellationToken, owner: owner);

    async Task<IEnumerable<FailedPartition>> EndBulk(
        bool isShutdown,
        bool throwOnFinalFlushError,
        SinkCollections? replayCollections = null,
        bool leaveReplay = false,
        CancellationToken cancellationToken = default,
        ProjectionId? owner = null)
    {
        var refusal = await CheckReplayOwnership(replayCollections);
        FailedPartition[] pending;
        lock (_bulkLock)
        {
            pending = _inFlight.SelectMany(batch => batch.Metadata.Values).Concat(_bulkOperationMetadata.Values)
                .Where(metadata => owner is null || metadata.Event is null || metadata.Event.Owner == owner)
                .GroupBy(metadata => (Owner: metadata.Event?.Owner, metadata.EventSourceId))
                .Select(partition => new FailedPartition(partition.Key.EventSourceId, partition.MinBy(metadata => metadata.RetryStart.Value).RetryStart)
                {
                    Owner = partition.Key.Owner,
                    Reason = "MongoDB bulk write outcome unknown (shutdown deadline)",
                    OutcomeUnknown = true
                }).ToArray();
        }

        // Cancellation is terminal for this sink by design: this path runs while its silo is stopping.
        await using var cancellation = cancellationToken.Register(_bulkCancellation.Cancel);
        TaskCompletionSource<bool> closing;
        try
        {
            closing = await BeginClosing(replayCollections is not null || leaveReplay, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            _bulkCancellation.Cancel();
            return pending;
        }

        // Bulk mode ends whatever the final flush does: a sink left in bulk mode would hold every later
        // write back until a thousand of them had queued up.
        var allowWaitingWrites = replayCollections is null;
        try
        {
            if (leaveReplay) collections.AbandonReplay();
            if (refusal is not null)
            {
                await RefuseReplayWindow(replayCollections!, isOpening: false);
                refusal.Throw();
            }

            var failures = await DrainClosingBulkWindow(isShutdown, throwOnFinalFlushError, cancellationToken, owner);
            allowWaitingWrites = true;
            return failures;
        }
        finally
        {
            if (cancellationToken.IsCancellationRequested)
            {
                // WaitAsync can finish before the deadline's cancellation callback runs. Disposing the
                // registration would then remove that callback, so cancel the driver explicitly too.
                _bulkCancellation.Cancel();
            }

            CloseBulkWindow(owner);
            ReleaseClosing(closing, allowWaitingWrites);
        }
    }

    async Task<IEnumerable<FailedPartition>> DrainClosingBulkWindow(bool isShutdown, bool throwOnFinalFlushError, CancellationToken cancellationToken, ProjectionId? owner)
    {
        try
        {
            var drain = await DrainBulk(cancellationToken);

            // A final flush whose outcome is unknown reports every partition it held. Only a replay throws instead,
            // because it abandons the rebuilt collection those partitions would have been recorded against.
            if (throwOnFinalFlushError)
            {
                var error = drain.Queued is { } queued ? TakeBatchError(queued) : null;
                if (error is not null) ExceptionDispatchInfo.Throw(error);
            }

            return TakeBulkFailures(drain.Batches, logErrors: isShutdown, owner: owner, includeOpen: isShutdown);
        }
        catch when (throwOnFinalFlushError)
        {
            logger.AbandoningReplayAfterFailedFlush(readModel.Identifier);
            collections.AbandonReplay();
            throw;
        }
    }

    async Task WaitForWindowAdmission()
    {
        Task<bool>? admission;
        lock (_bulkLock)
        {
            admission = _transitionClosesAdmission ? _closing?.Task : null;
        }

        if (admission is not null && !await admission.WaitAsync(_bulkCancellation.Token))
        {
            throw new BulkWindowLost("replay collection ownership was not established");
        }
    }

    async Task OpenReplayWindow(ReplayContext context, bool resume)
    {
        if (collections is not SinkCollections replayCollections)
        {
            var transition = await BeginClosing(closeAdmission: true, _bulkCancellation.Token);
            try
            {
                bool started;
                lock (_bulkLock)
                {
                    _bulkCancellation.Token.ThrowIfCancellationRequested();
                    started = StartBulkWindow(isReplay: true, resume);
                }

                if (started) await WaitForPreviousBatches();
                try
                {
                    await (resume ? collections.ResumeReplay(context) : collections.BeginReplay(context));
                    await EnsureIndexes();
                }
                catch
                {
                    if (started) CloseBulkWindow();
                    throw;
                }
            }
            finally
            {
                ReleaseClosing(transition);
            }

            return;
        }

        var refusal = await CheckReplayOwnership(replayCollections);
        var closing = await BeginClosing(closeAdmission: true, CancellationToken.None);
        try
        {
            if (refusal is not null)
            {
                await RefuseReplayWindow(replayCollections, isOpening: true);
                refusal.Throw();
            }

            await SwitchToReplayWindow(replayCollections, resume);
            if (!resume) await replayCollections.ClearValidatedReplay();

            // The shadow takes its indexes with it at promotion. Build them before admitting replay writes (#3942).
            await EnsureIndexes();
        }
        finally
        {
            ReleaseClosing(closing, allowWaitingWrites: refusal is null);
        }
    }

    async Task SwitchToReplayWindow(SinkCollections replayCollections, bool resume)
    {
        while (true)
        {
            Task[] submitted;
            lock (_bulkLock)
            {
                // Resuming an open replay keeps its route and identity. A replacement waits for
                // already-detached batches, then switches the identity and route together.
                if (resume && _bulkWindowId is not null && _bulkWindowIsReplay) return;

                if (_inFlight.Count == 0)
                {
                    _bulkCancellation.Token.ThrowIfCancellationRequested();
                    StartBulkWindow(isReplay: true, resume: false);
                    _bulkWindowHasFailedWrites = false;
                    _windowFailureOwners.Clear();
                    replayCollections.ResumeValidatedReplay();
                    return;
                }

                submitted = _inFlight.Select(batch => batch.Completion.Task).ToArray();
            }

            await Task.WhenAll(submitted);
        }
    }

    static async Task<ExceptionDispatchInfo?> CheckReplayOwnership(SinkCollections? replayCollections)
    {
        if (replayCollections is null) return null;

        // The active window must remain flushable while the ownership snapshot is fetched.
        try
        {
            await replayCollections.EnsureReplayNamesAreOwned();
            return null;
        }
        catch (Exception exception)
        {
            return ExceptionDispatchInfo.Capture(exception);
        }
    }

    async Task RefuseReplayWindow(SinkCollections replayCollections, bool isOpening)
    {
        Task[] submitted;
        lock (_bulkLock)
        {
            // Invalidate the window and discard its queue together. A concurrent flush can never
            // certify a window after any of its queued writes have been discarded.
            _bulkWindowId = null;
            DiscardQueuedWrites();
            submitted = _inFlight.Select(batch => batch.Completion.Task).ToArray();
        }

        // Preserve the old route until any detached work has reached its original collection.
        await Task.WhenAll(submitted);
        lock (_bulkLock)
        {
            _unreportedBulkOutcomes.Clear();
            if (isOpening) replayCollections.RefuseReplay();
            else if (!replayCollections.ReplayWasRefused) replayCollections.AbandonReplay();
            RestoreFailuresCoveredByReplay();
        }

        if (isOpening) CloseBulkWindow();
    }

    void CloseBulkWindow(ProjectionId? owner = null)
    {
        lock (_bulkLock)
        {
            _isBulkMode = false;
            _bulkWindowId = null;
            _bulkWindowHasFailedWrites = false;
            _windowFailureOwners.Clear();
            DiscardQueuedWrites();
            StopBlockingEventFailures(purge: true, owner);
            if (_bulkWindowIsReplay) StopBlockingUnreportedReplayFailures();
            _bulkWindowIsReplay = false;
            _windowOwners.Clear();
        }

        ClearBulkState();
    }

    void ReleaseClosing(TaskCompletionSource<bool> closing, bool allowWaitingWrites = true)
    {
        lock (_bulkLock)
        {
            _transitionClosesAdmission = false;
            _closing = null;
        }

        closing.SetResult(allowWaitingWrites);
    }

    async Task<TaskCompletionSource<bool>> BeginClosing(bool closeAdmission, CancellationToken cancellationToken)
    {
        var closing = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        while (true)
        {
            Task previousClosing;
            lock (_bulkLock)
            {
                if (_closing is null)
                {
                    _closing = closing;
                    _transitionClosesAdmission = closeAdmission;
                    return closing;
                }

                previousClosing = _closing.Task;
            }

            await previousClosing.WaitAsync(cancellationToken);
        }
    }

    /// <inheritdoc/>
    public Task PrepareInitialRun() => collections.PrepareInitialRun();

    /// <inheritdoc/>
    public Task BeginReplay(ReplayContext context) => OpenReplayWindow(context, resume: false);

    /// <inheritdoc/>
    public Task ResumeReplay(ReplayContext context) => OpenReplayWindow(context, resume: true);

    /// <inheritdoc/>
    /// <remarks>
    /// Ending a replay always takes the sink out of replay mode. The sink is cached and shared by every later write on
    /// this silo, so one left in replay mode would keep sending live changes to the replay collection, which nothing
    /// reads, until the process restarts.
    /// <para>
    /// Partitions that failed in the final flush do not hold back the promotion. They are returned so the observer
    /// records them and retries them from the event that failed - against the promoted collection, which holds every
    /// earlier event for the partition. Not promoting would leave the observer continuing from the end of the replay
    /// on top of the collection as it was before the replay began; another silo ending the same replay without
    /// failures would promote it regardless. Only a final flush that throws, leaving the outcome unknown and nothing
    /// recorded, abandons the rebuilt collection instead.
    /// </para>
    /// </remarks>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context) => EndReplayFor(context, owner: null);

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context, ProjectionId owner) => EndReplayFor(context, owner);

    async Task<IEnumerable<FailedPartition>> EndReplayFor(ReplayContext context, ProjectionId? owner)
    {
        try
        {
            var failedPartitions = await PromoteReplay(context, owner);
            lock (_bulkLock) ForgetFailuresCoveredByReplay(owner);
            return failedPartitions;
        }
        catch
        {
            lock (_bulkLock) RestoreFailuresCoveredByReplay();
            throw;
        }
    }

    async Task<IEnumerable<FailedPartition>> PromoteReplay(ReplayContext context, ProjectionId? owner)
    {
        var replayCollections = collections as SinkCollections;
        var failedPartitions = (await EndBulk(isShutdown: false, throwOnFinalFlushError: true, replayCollections, owner: owner)).ToArray();

        if (failedPartitions.Length > 0)
        {
            logger.EndingReplayWithFailedPartitions(readModel.Identifier, failedPartitions.Length);
        }

        _primaryState = null;
        try
        {
            if (replayCollections is not null)
            {
                await replayCollections.PromoteValidatedReplay(context);
            }
            else
            {
                await collections.EndReplay(context);
            }
        }
        finally
        {
            _primaryState = null;
        }

        return failedPartitions;
    }

    /// <inheritdoc/>
    public Task LeaveReplay() => LeaveReplayFor(owner: null);

    /// <inheritdoc/>
    public Task LeaveReplay(ProjectionId owner) => LeaveReplayFor(owner);

    async Task LeaveReplayFor(ProjectionId? owner)
    {
        // Before the flush below, which would create the read model's collection anew and hide that it is missing.
        var replayCollections = collections as SinkCollections;
        if (replayCollections is not null)
        {
            await replayCollections.EnsureReadModelIsInPlace();
        }

        // Whatever is still held back belongs to a replay that has been promoted without it. Writing it to the replay
        // collection would lose it, so it goes to the read model's own collection once replay mode is left.
        var failedPartitions = (await EndBulk(isShutdown: false, throwOnFinalFlushError: false, leaveReplay: true, owner: owner)).ToArray();
        lock (_bulkLock)
        {
            RestoreFailuresCoveredByReplay();
            ForgetFailuresOfDiscardedReplay(owner);

            // The flush can also have taken a live failure, for example one an earlier attempt to leave made available again. Nobody
            // reports what is taken here, so it is given back.
            ReturnFailures(owner, failedPartitions);
        }

        if (failedPartitions.Length > 0)
        {
            logger.LeavingReplayWithFailedPartitions(readModel.Identifier, failedPartitions.Length, failedPartitions.Count(partition => partition.OutcomeUnknown));
        }

        // After the flush, so that no position the replay recorded is left.
        if (replayCollections is not null)
        {
            await replayCollections.ForgetPositionsOfUnpromotedReplay();
        }
    }

    /// <inheritdoc/>
    public Task Remove(ReadModelContainerName containerName) => collections.Remove(containerName);

    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue)
    {
        var timeMode = await CaptureMode();
        await SettleGuardedBulkReads();
        TrackContentSearch();
        if (_isBulkMode)
        {
            foreach (var cacheKey in _bulkChildIndex.Find(childPropertyPath, childValue, _bulkStateCache))
            {
                if (_bulkKeysByCacheKey.TryGetValue(cacheKey, out var rootKey))
                {
                    return new Option<Key>(rootKey);
                }
            }
        }

        var collection = Collection;

        var mongoPropertyPath = childPropertyPath.ToMongoDB();

        // Scalar values are deliberately NOT converted through the schema, unlike the join filter in ChangesetConverter. The two
        // look like the same defect and are not, because this lookup only ever RESOLVES A KEY and the join write
        // no longer depends on it having found one:
        //
        // - For a root-level join this is asked with the read model's own key property and the join source's raw
        //   event source id, so on a Guid-keyed model it compares a string against BinData and misses. Making it
        //   match changes the resolved key from that string to the root's typed _id, and Joined.Key is derived
        //   from the resolved key - so a join declared on a STRING column (the shadow-column shape a consumer
        //   adopts precisely because their id is Guid-backed) would start comparing BinData against a string and
        //   stop matching. A correct fix therefore has to carry the original value through as ResolvedKey.JoinKey
        //   at the same time; the two changes are not separable.
        // - The bulk branch above answers the same question by CLR equality over cached state, and the SQL and
        //   in-memory sinks answer it differently again - SQL only for a JSON column, in-memory by CLR value.
        //   Converting here alone makes one sink resolve a key the other three do not, which is the divergence
        //   the framework rules single out as worse than the miss.
        //
        // What it would take: JoinKey propagation in KeyResolvers.ForJoin, the same conversion in the bulk
        // branch, a parity pass over the SQL and in-memory sinks, and specs covering a root-level join on a
        // string column against a Guid-keyed read model in every one of them.
        // ChildIdentifierFilter converts composites to their stored shape and matches them order-tolerantly (#6329); scalars stay raw.
        var filter = ChildIdentifierFilter.MatchingInRoot(mongoPropertyPath, childValue, timeMode.Converter, childPropertyPath);

        using var result = await collection.FindAsync(
            filter,
            new FindOptions<BsonDocument>
            {
                Projection = Builders<BsonDocument>.Projection.Include("_id"),
                Limit = 1
            });

        var document = await result.FirstOrDefaultAsync();

        if (document is not null && document.TryGetValue("_id", out var idValue))
        {
            return new Option<Key>(KeyFromStoredId(idValue, timeMode));
        }

        return Option<Key>.None();
    }

    /// <inheritdoc/>
    /// <remarks>
    /// Asks exactly what the root join write asks: it flushes what a bulk window holds before it filters, and filters on
    /// the value converted for the joined-on column. A row only buffered, or stored differently than the raw value, is
    /// matched here exactly when the write would update it. The conversion diagnostic is left to the write.
    /// </remarks>
    public async Task<bool> HasJoinMatch(PropertyPath joinOnProperty, object joinValue)
    {
        var timeMode = await CaptureMode();
        if (IsInBulkMode)
        {
            // Failures of the flushed batch stay in the ledger until the window drains, where they are reported.
            // Batches already in flight are awaited too, so a row on its way to the collection is seen.
            await CompleteNextBulkBatch();
            BulkBatch[] inFlight;
            lock (_bulkLock)
            {
                inFlight = [.. _inFlight];
            }

            await Task.WhenAll(inFlight.Select(batch => batch.Completion.Task));
        }

        var target = JoinFilterTarget.ForRoot(timeMode.Converter, joinOnProperty, joinValue, () => { });
        if (target.HasNoValue)
        {
            return false;
        }

        using var result = await Collection.FindAsync(
            target.ToFilter(),
            new FindOptions<BsonDocument> { Projection = Builders<BsonDocument>.Projection.Include("_id"), Limit = 1 });
        return await result.FirstOrDefaultAsync() is not null;
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<Key>> FindKeysHoldingChild(ChildRemovedFromAll childRemoved)
    {
        var timeMode = await CaptureMode();
        await SettleGuardedBulkReads();
        TrackContentSearch();
        var (keys, cachedIdentities) = CollectCachedChildHolders(childRemoved, timeMode);

        using var cursor = await Collection.FindAsync(
            ChildHolderFilter(childRemoved, timeMode),
            new FindOptions<BsonDocument> { Projection = Builders<BsonDocument>.Projection.Include("_id") });

        foreach (var document in await cursor.ToListAsync())
        {
            if (!document.TryGetValue("_id", out var idValue)) continue;
            if (!cachedIdentities.Contains(SinkCacheKey.Identity(idValue))) keys.Add(KeyFromChildHolderId(idValue, timeMode));
        }

        return keys;
    }

    /// <summary>
    /// Collects pending child holders and their BSON identities so a persisted hit cannot repeat a cached parent.
    /// </summary>
    /// <param name="childRemoved">The child location and identity to match.</param>
    /// <param name="timeMode">How the container holds times of day.</param>
    /// <returns>The pending roots and their stored identities.</returns>
    (HashSet<Key> Keys, HashSet<BsonValue> Identities) CollectCachedChildHolders(ChildRemovedFromAll childRemoved, SinkTimeMode timeMode)
    {
        var keys = new HashSet<Key>();
        var cachedIdentities = new HashSet<BsonValue>();
        foreach (var cachedKey in FindBulkKeysHoldingChild(childRemoved, timeMode))
        {
            var id = timeMode.Converter.ToBsonValue(cachedKey);
            if (!cachedIdentities.Add(SinkCacheKey.Identity(id))) continue;
            keys.Add(id is BsonDocument document ? new ChildHolderDocumentKey(cachedKey.Value, document) : cachedKey);
        }

        return (keys, cachedIdentities);
    }

    /// <summary>
    /// Restores a child holder's key for subsequent keyed reads and writes.
    /// </summary>
    /// <param name="id">The holder's stored identity.</param>
    /// <param name="timeMode">How the container holds times of day.</param>
    /// <returns>The root key with no child indexers.</returns>
    Key KeyFromChildHolderId(BsonValue id, SinkTimeMode timeMode)
    {
        if (id is not BsonDocument document)
        {
            return KeyFromStoredId(id, timeMode);
        }

        var schema = readModel.GetSchemaForLatestGeneration();
        var keyName = schema.HasKeyProperty() ? schema.GetKeyProperty().Name : schema.GetLikelyKeyPropertyName();
        var parts = timeMode.ExpandoObjectConverter.ToExpandoObject(document, keyName is null ? new() : schema.GetSchemaForPropertyPath(keyName));
        return new ChildHolderDocumentKey(parts, document);
    }

    /// <summary>
    /// Restores a root key from its stored identity, so that keyed reads and writes reach the same root.
    /// </summary>
    /// <param name="id">The root's stored identity.</param>
    /// <param name="timeMode">How the container holds times of day.</param>
    /// <returns>The root key with no child indexers.</returns>
    /// <remarks>
    /// A date is read back as the type the schema gives the key. Its text matches no stored identity.
    /// </remarks>
    Key KeyFromStoredId(BsonValue id, SinkTimeMode timeMode)
    {
        if (id.IsGuid)
        {
            return new Key(id.AsGuid, ArrayIndexers.NoIndexers);
        }

        if (id is not BsonDateTime)
        {
            return new Key(id.ToString()!, ArrayIndexers.NoIndexers);
        }

        var schema = readModel.GetSchemaForLatestGeneration();
        var keyName = schema.HasKeyProperty() ? schema.GetKeyProperty().Name : schema.GetLikelyKeyPropertyName();
        IDictionary<string, object?> typed = string.IsNullOrEmpty(keyName)
            ? new ExpandoObject()
            : timeMode.ExpandoObjectConverter.ToExpandoObject(new BsonDocument(keyName, id), schema);
        return new Key(typed.Values.FirstOrDefault() ?? id.ToString()!, ArrayIndexers.NoIndexers);
    }

    IEnumerable<Key> FindBulkKeysHoldingChild(ChildRemovedFromAll childRemoved, SinkTimeMode timeMode)
    {
        if (!_isBulkMode)
        {
            yield break;
        }

        var pathSegments = childRemoved.ChildrenProperty.Segments.Concat(childRemoved.IdentifiedByProperty.Segments).ToArray();
        foreach (var (cacheKey, cachedState) in _bulkStateCache)
        {
            if (BulkStateValueMatch.TryFindValueInDocument(cachedState, pathSegments, 0, childRemoved.Key, timeMode.Format) && _bulkKeysByCacheKey.TryGetValue(cacheKey, out var cachedKey))
            {
                // The cached write key may carry child array indexers; the parent document is identified by its root key only.
                yield return cachedKey with { ArrayIndexers = ArrayIndexers.NoIndexers };
            }
        }
    }

    /// <inheritdoc/>
    public async Task EnsureIndexes()
    {
        var collection = Collection;
        try
        {
            // Capturing comes before the first index, so a missing text container is not created implicitly as one of dates.
            var timeMode = await CaptureMode();

            using var cursor = await collection.Indexes.ListAsync();
            var existingIndexes = await cursor.ToListAsync();
            if (existingIndexes.Count == 0 && await FinishInterruptedPromotion())
            {
                timeMode = await CaptureMode();
                using var refreshed = await collection.Indexes.ListAsync();
                existingIndexes = await refreshed.ToListAsync();
            }

            if (timeMode.Format == TimeOfDayFormat.Text && !TextTimeContainer.HasContainerIndex(existingIndexes))
            {
                // Creating it here would mark a container that has replaced the one the format was read from.
                TimeModes?.Forget();
                throw new IncompleteTextTimeContainer(collection.CollectionNamespace.CollectionName);
            }

            var collation = new Lazy<Task<BsonValue>>(() => GetCollectionCollation(collection));

            var initializedIndex = new IndexDefinition(WellKnownProperties.ReadModelInstanceInitialized);
            var indexes = readModel.Indexes.Any(index => index.Signature == initializedIndex.Signature)
                ? readModel.Indexes
                : readModel.Indexes.Append(initializedIndex);
            foreach (var declared in indexes)
            {
                ReadModelIndexKeys.Validate(declared, readModel.GetSchemaForLatestGeneration());
                var stored = ReadModelIndexKeys.Stored(declared);
                var indexName = ReadModelIndexKeys.Name(stored);
                var keys = ReadModelIndexKeys.For(stored);

                if (!await IsIndexPresent(existingIndexes, keys, collation))
                {
                    await CreateIndex(collection, keys, indexName, collation);
                }

                await DropLegacyIndex(collection, existingIndexes, declared, collation);
            }
        }
        catch (Exception exception) when (MongoDBAuthorizationErrors.IsUnauthorized(exception, out var operation))
        {
            var ns = collection.CollectionNamespace;
            authorizationDiagnostics.Record(new(ns.DatabaseNamespace.DatabaseName, ns.CollectionName, operation ?? nameof(EnsureIndexes)));
            throw;
        }

        authorizationDiagnostics.Clear(collection.CollectionNamespace.DatabaseNamespace.DatabaseName, collection.CollectionNamespace.CollectionName);
    }

    /// <summary>
    /// Finishes a promotion that was cut short before indexes are created on the primary collection. Creating an index
    /// creates a missing collection, and an empty primary would hide the rebuilt collection beside it (#7293).
    /// </summary>
    /// <returns>True when the primary collection may have been put in place and its indexes must be listed again.</returns>
    async Task<bool> FinishInterruptedPromotion()
    {
        if (collections is not SinkCollections { RoutesToPrimary: true } sinkCollections)
        {
            return false;
        }

        if (!await sinkCollections.FinishInterruptedPromotion())
        {
            return false;
        }

        _primaryState = null;
        return true;
    }

    static async Task<bool> IsIndexPresent(List<BsonDocument> existingIndexes, BsonDocument keys, Lazy<Task<BsonValue>> collation)
    {
        // The name is not evidence: any managed name (current or earlier) is reused only when key, options and effective collation all match.
        var candidates = existingIndexes.FindAll(index => HasMatchingKeyAndOptions(index, keys));
        if (candidates.Count == 0)
        {
            return false;
        }

        var effectiveCollation = await collation.Value;
        return candidates.Exists(index => GetCollation(index).Equals(effectiveCollation));
    }

    static async Task CreateIndex(IMongoCollection<BsonDocument> collection, BsonDocument keys, string name, Lazy<Task<BsonValue>> collation)
    {
        try
        {
            await collection.Indexes.CreateOneAsync(new CreateIndexModel<BsonDocument>(keys, new CreateIndexOptions { Name = name, Background = true }));
        }
        catch (MongoCommandException exception) when (exception.Code is IndexOptionsConflict or IndexKeySpecsConflict)
        {
            // A node running another version may have created the equivalent index under its own name since we listed.
            // Accept that only when a fresh listing proves an equivalent index exists; anything else is a real conflict.
            using var cursor = await collection.Indexes.ListAsync();
            var current = await cursor.ToListAsync();
            if (!await IsIndexPresent(current, keys, collation))
            {
                throw;
            }
        }
    }

    /// <inheritdoc/>
    public Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        GetInstances(occurrence, skip, take, ReadModelInstanceVisibility.InitializedOnly);

    /// <inheritdoc/>
    public async Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        // Resolved exactly like ObserveInstances, so the count and the page of an observed response come from the same collection.
        string containerName = occurrence ?? readModel.ContainerName;
        var collection = collections.GetCollection(containerName);
        var request = new PageRequest(collection, containerName, occurrence is null, skip, take, visibility);
        var timeMode = occurrence is null ? await CapturePrimaryMode() : await CaptureMode();
        return await (occurrence is null ? WithPrimaryRetry(() => ReadPrimaryInstances(request, timeMode)) : ReadInstances(request, timeMode));
    }

    async Task<ReadModelInstances> ReadPrimaryInstances(PageRequest request, SinkTimeMode timeMode)
    {
        var before = _primaryState ??= await GetPrimaryState(request.Collection.Database);
        var result = await ReadInstances(request, timeMode);

        // The count and the page are separate reads, so even a page with rows can carry the count of the primary it replaced.
        var after = await GetPrimaryState(request.Collection.Database);
        if (after.PrimaryExists != before.PrimaryExists || after.PrimaryId != before.PrimaryId)
        {
            throw new ReadModelPrimaryIsChanging(readModel.ContainerName);
        }

        return result;
    }

    async Task<ReadModelInstances> ReadInstances(PageRequest request, SinkTimeMode timeMode)
    {
        var totalCount = await request.Collection.CountDocumentsAsync(VisibleInstancesFilter(request.Visibility));
        var instances = await ReadPage(request, timeMode, CancellationToken.None);
        return new ReadModelInstances(instances, totalCount);
    }

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        ObserveInstances(occurrence, skip, take, ReadModelInstanceVisibility.InitializedOnly);

    /// <inheritdoc/>
    /// <remarks>
    /// Changes are observed through a MongoDB change stream shared by every observer of the collection (see
    /// <see cref="IReadModelChangeStreams"/>), so a write made by any silo is seen, not only one made through this
    /// sink instance. Every batch of changes re-reads the page once, so a burst of writes costs one query rather
    /// than one per write.
    /// <para>
    /// Without an explicit occurrence the primary collection is observed, even while a replay is in progress:
    /// the replay rebuilds its own collection, and the primary one keeps the previous state until the replay
    /// ends and promotes the rebuilt collection - which the stream sees as a rename and answers with a fresh page.
    /// </para>
    /// <para>
    /// A replay promotion renames the primary collection aside and then renames the rebuilt one into its place, so a
    /// read that runs inside that window would find no collection and report an empty read model. A promotion is in
    /// progress only while the primary collection is absent and the promoting collection exists. Observing the primary
    /// collection therefore looks at the collections before and after an empty read:
    /// no page is emitted when a promotion is in progress before the read - the read is skipped - or when one is in
    /// progress after an empty read, or when the primary collection is not the one that was there before the read (it
    /// was renamed or replaced in between). The rename into place is what triggers the read that follows. A collection
    /// that has never been created, has been dropped or is genuinely empty is an empty read model, and emits the empty
    /// page. The checks are one listCollections command before every read and one more after every empty page.
    /// Observing an explicit occurrence never holds a page back.
    /// </para>
    /// <para>
    /// The promoting collection alone does not mean a promotion is in progress: a silo that dies between claiming the
    /// replay collection and renaming it into place, or a rename that fails, leaves it behind until the next replay
    /// begins. Next to an existing primary collection it is ignored, and reads and emissions proceed normally. If such
    /// a crash left the primary collection absent as well, the next write recreates it and observation resumes.
    /// </para>
    /// </remarks>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        string containerName = occurrence ?? readModel.ContainerName;
        var collection = collections.GetCollection(containerName);
        var isPrimary = occurrence is null;
        return changeStreams
            .Observe(
                collection.Database,
                containerName,
                cancellationToken => ReadObservedPage(new(collection, containerName, isPrimary, skip, take, visibility), cancellationToken))
            .Where(page => page is not null)
            .Select(page => page!);
    }

    async Task<IEnumerable<ExpandoObject>?> ReadObservedPage(PageRequest request, CancellationToken cancellationToken)
    {
        var collection = request.Collection;
        var containerName = request.ContainerName;
        var timeMode = request.IsPrimary ? await CapturePrimaryMode() : await CaptureMode();
        if (!request.IsPrimary)
        {
            return await ReadPage(request, timeMode, cancellationToken);
        }

        var before = await GetCollectionState(collection.Database, containerName, cancellationToken);
        if (before.IsPromotionInProgress)
        {
            return null;
        }

        var page = await ReadPage(request, timeMode, cancellationToken);
        if (page.Any())
        {
            return page;
        }

        var after = await GetCollectionState(collection.Database, containerName, cancellationToken);
        return after.IsPromotionInProgress || after.PrimaryExists != before.PrimaryExists || after.PrimaryId != before.PrimaryId ? null : page;
    }

    async Task<CollectionState> GetCollectionState(IMongoDatabase database, string containerName, CancellationToken cancellationToken)
    {
        var promotingName = collections.PromotingCollectionName;
        var options = new ListCollectionsOptions { Filter = CollectionNameFilter.MatchingAny(containerName, promotingName) };
        using var cursor = await database.ListCollectionsAsync(options, cancellationToken);
        var listed = await cursor.ToListAsync(cancellationToken);
        var primary = listed.FirstOrDefault(collection => collection["name"] == containerName);
        var promotingExists = listed.Exists(collection => collection["name"] == promotingName);
        var primaryId = primary?.GetValue("info", new BsonDocument()).AsBsonDocument.GetValue("uuid", BsonNull.Value);
        return new CollectionState(promotingExists, primary is not null, primaryId);
    }

    /// <summary>
    /// Selects visible roots using the marker index. Missing, null and non-Boolean scalars stay visible;
    /// Boolean false and arrays containing it (which kernel writers never store) are hidden.
    /// </summary>
    /// <param name="visibility">The <see cref="ReadModelInstanceVisibility"/>; <see cref="ReadModelInstanceVisibility.IncludeUninitialized"/> applies no marker filter.</param>
    /// <returns>The visible-root filter.</returns>
    static FilterDefinition<BsonDocument> VisibleInstancesFilter(ReadModelInstanceVisibility visibility) =>
        visibility == ReadModelInstanceVisibility.IncludeUninitialized
            ? FilterDefinition<BsonDocument>.Empty
            : new BsonDocument(WellKnownProperties.ReadModelInstanceInitialized, new BsonDocument("$ne", false));

    async Task<IEnumerable<ExpandoObject>> ReadPage(PageRequest request, SinkTimeMode timeMode, CancellationToken cancellationToken)
    {
        var documents = await request.Collection
            .Find(VisibleInstancesFilter(request.Visibility))
            .Sort(Builders<BsonDocument>.Sort.Ascending("_id"))
            .Skip(request.Skip)
            .Limit(request.Take)
            .ToListAsync(cancellationToken);

        var schema = readModel.GetSchemaForLatestGeneration();
        return documents.Select(document => timeMode.ExpandoObjectConverter.ToExpandoObject(document, schema)).ToArray();
    }

    /// <summary>
    /// Narrows a write positioned in an array by array filters to the documents holding that array. Against a document
    /// without it — a root whose children were all removed, or one the write would upsert — MongoDB fails the whole update
    /// with error 2 and the partition fails on every retry. Such a write is a no-op instead, exactly as when the array
    /// exists and no element matches.
    /// </summary>
    /// <param name="write">The write to narrow.</param>
    /// <returns>The narrowed write.</returns>
    static UpdateWrite ScopeToExistingArrays(UpdateWrite write)
    {
        var requiredArrayPaths = write.Converted.RequiredArrayPaths;
        if (requiredArrayPaths.Count == 0)
        {
            return write;
        }

        var filter = Builders<BsonDocument>.Filter.And([write.Filter, .. requiredArrayPaths.Select(path => Builders<BsonDocument>.Filter.Exists(path))]);
        return write with { Filter = filter, IsUpsert = false };
    }

    static bool IsDirectKeyScopedChange(Change change) =>
        change is PropertiesChanged<ExpandoObject> or ChildAdded or ChildRemoved;

    static bool IsConstructiveChange(Change change) =>
        change is ChildAdded or ChildRemoved;

    static bool HasActualRootLevelJoin(IEnumerable<Change> changes) =>
        changes
            .OfType<Joined>()
            .Any(joined => !joined.ArrayIndexers.All.Any());

    /// <summary>
    /// Builds the clause that restricts a write to documents that have not yet observed the given event.
    /// </summary>
    /// <param name="eventSequenceNumber">The <see cref="EventSequenceNumber"/> about to be applied.</param>
    /// <param name="timeMode">How the container holds times of day.</param>
    /// <returns>The <see cref="FilterDefinition{TDocument}"/> matching documents behind the watermark.</returns>
    /// <remarks>
    /// Documents written before the watermark property existed carry no value at all, which the
    /// <c language="csharp">$exists</c> clause admits so they establish it on their first guarded write.
    /// </remarks>
    static FilterDefinition<BsonDocument> BelowWatermark(EventSequenceNumber eventSequenceNumber, SinkTimeMode timeMode) =>
        Builders<BsonDocument>.Filter.Or(
            Builders<BsonDocument>.Filter.Exists(WellKnownProperties.LastHandledEventSequenceNumber, false),
            Builders<BsonDocument>.Filter.Lt(WellKnownProperties.LastHandledEventSequenceNumber, timeMode.Converter.ToBsonValue(eventSequenceNumber)));

    void RecordBulkWatermark(string cacheKey, ulong eventSequenceNumber) =>
        _bulkWatermarks.AddOrUpdate(
            cacheKey,
            static (_, incoming) => incoming,
            static (_, current, incoming) => Math.Max(current, incoming),
            eventSequenceNumber);

    static bool HasMatchingKeyAndOptions(BsonDocument index, BsonDocument keys) =>
        index.GetValue("key", BsonNull.Value).Equals(keys) &&
        index.GetValue("unique", false) == false &&
        index.GetValue("prepareUnique", false) == false &&
        index.GetValue("sparse", false) == false &&
        index.GetValue("hidden", false) == false &&
        !index.Contains("partialFilterExpression") &&
        !index.Contains("expireAfterSeconds");

    static BsonValue GetCollation(BsonDocument definition)
    {
        // MongoDB 9 lists simple index collation explicitly; older servers omit it. Both mean binary comparison.
        return definition.GetValue("collation", new BsonDocument("locale", "simple"));
    }

    async Task<BsonValue> GetCollectionCollation(IMongoCollection<BsonDocument> collection)
    {
        // An index without an explicit collation inherits the collection's default. Compare that effective
        // collation as well as the key, so an index for different string comparisons is not mistaken for ours.
        using var cursor = await collection.Database.ListCollectionsAsync(new ListCollectionsOptions
        {
            Filter = new BsonDocument("name", collection.CollectionNamespace.CollectionName)
        });
        var definitions = await cursor.ToListAsync();
        var options = definitions.FirstOrDefault()?.GetValue("options", new BsonDocument()).AsBsonDocument ?? new BsonDocument();
        return GetCollation(options);
    }

    /// <summary>
    /// Queues an operation into the open bulk window, together with the bulk state that describes it.
    /// </summary>
    /// <param name="operation">The <see cref="WriteModel{TDocument}"/> to queue.</param>
    /// <param name="key">The <see cref="Key"/> the operation is for.</param>
    /// <param name="options">The <see cref="SinkWriteOptions"/> of the write, with the partition and event the operation is reported under if its batch fails.</param>
    /// <param name="whenQueued">Optional update of the bulk state, made atomically with queueing the operation.</param>
    /// <returns>True if the operation was queued; false if no bulk window is open and the caller must write directly.</returns>
    /// <exception cref="BulkWindowLost">The replay transition refused ownership while this write was waiting.</exception>
    /// <exception cref="SinkWriteRefused">A rejected write refused the event the operation belongs to.</exception>
    /// <remarks>
    /// Checking the window and queueing happen under one lock, so <see cref="EndBulk()"/> either flushes the operation or
    /// never admits it. While a window is closing, the caller waits for it to finish before it is told to write directly.
    /// </remarks>
    async Task<bool> AddToBulk(WriteModel<BsonDocument> operation, Key key, SinkWriteOptions options, Action? whenQueued = null)
    {
        var timeMode = options.TimeMode;
        var metadata = new BulkOperationMetadata(key, options.PartitionOr(key), options.RetryStart, options.Event);
        while (true)
        {
            Task<bool>? closing;
            BulkBatch? full = null;
            bool isQueueing;
            bool mustWait;
            lock (_bulkLock)
            {
                ThrowIfRefused(options.Event);
                isQueueing = _isBulkMode;
                closing = _closing?.Task;
                mustWait = closing is not null && _transitionClosesAdmission;
                if (isQueueing && closing is null)
                {
                    var destination = writes.MaxBatchSize.HasValue ? timeMode.Converter.ToBsonValue(key) : null;
                    if (TryQueueBulkWrite(operation, metadata, destination, timeMode))
                    {
                        TrackQueuedDocument(options.Event, key, timeMode);
                        whenQueued?.Invoke();
                        return true;
                    }

                    // Detach under the admission lock: concurrent producers cannot overfill a fenced batch.
                    full = TakeBulkBatch();
                }
            }

            if (!isQueueing && !mustWait)
            {
                // The window stopped queueing since the write was planned, so the write goes out directly, after what is still queued.
                await SettleBeforeDirectWrite(options.Event, writesDirectly: true);
                return false;
            }

            if (full is not null)
            {
                // Leave failures in the outcome ledger for FlushBulk/EndBulk; never consume and discard them here.
                await CompleteBulkBatch(full);
            }
            else if (!await closing!)
            {
                throw new BulkWindowLost("replay collection ownership was not established");
            }
        }
    }

    bool TryQueueBulkWrite(WriteModel<BsonDocument> operation, BulkOperationMetadata metadata, BsonValue? destination, SinkTimeMode timeMode)
    {
        // One batch has one mode, so a queue made with another mode is detached first.
        if (_bulkOperations.Count > 0 && _queuedMode != timeMode)
        {
            return false;
        }

        if (writes.MaxBatchSize is { } cap && _bulkDestinations.Count >= cap && !_bulkDestinations.Contains(destination!))
        {
            return false;
        }

        _bulkOperationMetadata[_bulkOperations.Count] = metadata;
        _bulkOperations.Add(operation);
        _queuedMode = timeMode;
        if (destination is not null) _bulkDestinations.Add(destination);
        _currentBulkSize += EstimateOperationSize(operation);
        return true;
    }

    async Task<IEnumerable<FailedPartition>> FlushBulkIfNeeded(ProjectionId? owner)
    {
        bool shouldFlush;
        lock (_bulkLock)
        {
            shouldFlush = _bulkOperations.Count >= MaxBulkOperations || _currentBulkSize >= MaxBulkSizeInBytes ||
                (writes.MaxBatchSize is { } cap && _bulkDestinations.Count >= cap);
        }

        if (shouldFlush)
        {
            return await ExecuteBulk(owner);
        }

        return [];
    }

    async Task<IEnumerable<FailedPartition>> ExecuteBulk(ProjectionId? owner)
    {
        // A batch whose outcome is unknown reports every partition it held, whichever writer queued them,
        // instead of throwing to the one writer that happened to fill it. It is never sent again.
        var batch = await CompleteNextBulkBatch();
        return batch is null ? [] : TakeBulkFailures([batch], owner: owner);
    }

    async Task<BulkBatch?> CompleteNextBulkBatch()
    {
        var batch = TakeBulkBatch();
        if (batch is not null)
        {
            await CompleteBulkBatch(batch);
        }

        return batch;
    }

    async Task<BulkDrain> DrainBulk(CancellationToken cancellationToken = default)
    {
        BulkBatch? queued;
        BulkBatch[] pending;
        lock (_bulkLock)
        {
            queued = TakeBulkBatch();
            pending = _unreportedBulkOutcomes.Keys.Concat(_inFlight).Distinct().ToArray();
        }

        if (queued is not null)
        {
            // CompleteBulkBatch observes every driver failure, even if the driver ignores cancellation.
            _ = CompleteBulkBatch(queued);
        }

        try
        {
            // Completions never fault: failures belong to the outcome ledger.
            await Task.WhenAll(pending.Select(batch => batch.Completion.Task)).WaitAsync(cancellationToken);
        }
        catch (OperationCanceledException exception) when (cancellationToken.IsCancellationRequested)
        {
            foreach (var batch in pending.Where(batch => !batch.Completion.Task.IsCompleted))
            {
                RecordUnknownOutcome(batch, exception);
            }
        }
        return new(queued, pending);
    }

    async Task CompleteBulkBatch(BulkBatch batch)
    {
        BulkOutcome? outcome = null;
        Exception? error = null;
        try
        {
            await Task.WhenAll(batch.Predecessors).WaitAsync(_bulkCancellation.Token);
            outcome = new((await WriteBatch(batch, _bulkCancellation.Token)).ToArray(), null);
        }
        catch (Exception exception)
        {
            error = exception;
        }

        try
        {
            if (outcome is not null)
            {
                RecordBulkOutcome(batch, outcome);
            }
            else
            {
                RecordUnknownOutcome(batch, error!);
            }

            foreach (var pendingDelete in batch.FlushedPendingDeletes)
            {
                // A newer mark belongs to a delete queued after this batch was detached.
                ((ICollection<KeyValuePair<string, long>>)_bulkPendingDeletes).Remove(pendingDelete);
            }
        }
        finally
        {
            // The batch runs detached, so whoever awaits its completion must never be left waiting.
            batch.Completion.TrySetResult();
        }
    }

    void RecordUnknownOutcome(BulkBatch batch, Exception error)
    {
        lock (_bulkLock)
        {
            // A shutdown deadline can record the outcome while the write still runs. Only the first one refuses events.
            if (batch.Outcome is null) RecordBulkOutcome(batch, UnknownBatchOutcome(batch, error));
        }
    }

    void RecordBulkOutcome(BulkBatch batch, BulkOutcome outcome)
    {
        lock (_bulkLock)
        {
            if (batch.Outcome is not null)
            {
                return;
            }

            batch.Outcome = outcome;
            FilterClaimedFailures(batch, outcome);
            _bulkWindowHasFailedWrites |= outcome.Failures.Length > 0 || outcome.Error is not null;
            _windowFailureOwners.UnionWith(outcome.Failures.Select(failure => failure.Owner));
            if (outcome.Error is not null && outcome.Failures.Length == 0) _windowFailureOwners.Add(null);
            _inFlight.Remove(batch);

            // The eviction below can drop the state of an instance that a later event has queued a write for.
            _readsMustSettle |= outcome.Failures.Length > 0 && batch.Metadata.Values.Any(metadata => metadata.Event is not null);
            var failedPartitions = outcome.Failures.Select(failure => failure.EventSourceId).ToHashSet();
            var failedReadModels = batch.Metadata.Values
                .Where(metadata => failedPartitions.Contains(metadata.EventSourceId))
                .Select(metadata => metadata.ReadModelKey)
                .Distinct();
            foreach (var readModelKey in failedReadModels)
            {
                EvictBulkCache(SinkCacheKey.For(batch.TimeMode.Converter.ToBsonValue(readModelKey)));
            }
        }
    }

    BulkOutcome UnknownBatchOutcome(BulkBatch batch, Exception error)
    {
        lock (_bulkLock)
        {
            // Operations of an event that was refused before were never sent, and their failure is recorded already.
            int[] sent = [.. batch.Metadata.Keys.Order().Where(index => !IsRefused(batch, index))];
            var failures = sent.Select(index => batch.Metadata[index])
                .GroupBy(metadata => (Owner: metadata.Event?.Owner, metadata.EventSourceId))
                .Select(partition => new FailedPartition(partition.Key.EventSourceId, partition.MinBy(metadata => metadata.RetryStart.Value).RetryStart)
                {
                    Owner = partition.Key.Owner,
                    Reason = $"MongoDB bulk write outcome unknown ({error.GetType().Name})",
                    OutcomeUnknown = true
                }).ToArray();
            RefuseDependents(batch, sent, _noOperations, failures);
            return new(EarliestOfEachPartition(failures.Concat(FailuresOfOperations(batch)).Concat(batch.RefusedEvents)), error);
        }
    }

    Exception? TakeBatchError(BulkBatch batch)
    {
        lock (_bulkLock)
        {
            if (!_unreportedBulkOutcomes.TryGetValue(batch, out var outcome))
            {
                return null;
            }

            if (outcome.Error is null)
            {
                return null;
            }

            _unreportedBulkOutcomes.Remove(batch);
            return outcome.Error;
        }
    }

    /// <summary>
    /// Takes the eligible failures from completed batches, leaving other owners' and open events' failures in the ledger.
    /// </summary>
    /// <param name="batches">The batches whose outcomes to inspect.</param>
    /// <param name="logErrors">Whether to log batches with an unknown outcome.</param>
    /// <param name="owner">The projection reporting the failures; null takes those of every projection.</param>
    /// <param name="includeOpen">Whether to take failures of open events at shutdown.</param>
    /// <param name="ending">The event taking its own partition's failures, if any.</param>
    /// <param name="settled">The batches the caller waited for itself, when it also inspects others.</param>
    /// <returns>The failures taken by this caller.</returns>
    List<FailedPartition> TakeBulkFailures(IEnumerable<BulkBatch> batches, bool logErrors = false, ProjectionId? owner = null, bool includeOpen = false, QueuedEvent? ending = null, HashSet<BulkBatch>? settled = null)
    {
        var failures = new List<FailedPartition>();
        lock (_bulkLock)
        {
            foreach (var batch in batches.ToArray())
            {
                if (!_unreportedBulkOutcomes.TryGetValue(batch, out var outcome)) continue;

                var kept = new List<FailedPartition>();
                foreach (var failure in outcome.Failures)
                {
                    if (MayTakeFailure(failure, owner, includeOpen, ending)) failures.Add(failure);
                    else kept.Add(failure);
                }

                if (logErrors && outcome.Error is not null && kept.Count < outcome.Failures.Length)
                {
                    logger.ShutdownBulkWriteOutcomeUnknown((batch.Collection ?? Collection).CollectionNamespace.CollectionName, readModel.Identifier, outcome.Error.GetType().Name, outcome.Failures.Length);
                }

                // An event takes only failures of its own. The end of a replay still has to see the error of the batch.
                var keepsError = outcome.Error is not null && (ending is not null || (_bulkWindowIsReplay && settled?.Contains(batch) == false));
                if (kept.Count == 0 && !keepsError) _unreportedBulkOutcomes.Remove(batch);
                else _unreportedBulkOutcomes[batch] = outcome with { Failures = [.. kept] };
            }

            TakeReturnedFailures(failures, owner, includeOpen, ending);
            foreach (var failure in EarliestOfEachPartition(failures)) RememberTaken(failure);
        }

        return [.. EarliestOfEachPartition(failures)];
    }

    void FilterClaimedFailures(BulkBatch batch, BulkOutcome outcome)
    {
        var failures = outcome.Failures.Where(failure => failure.Owner is not { } owner ||
            !batch.ClaimedFailures.TryGetValue((owner, failure.EventSourceId), out var from) || failure.EventSequenceNumber.Value < from.Value).ToArray();
        _unreportedBulkOutcomes.Add(batch, outcome with { Failures = failures });
    }

    BulkBatch? TakeBulkBatch()
    {
        lock (_bulkLock)
        {
            if (_bulkOperations.Count == 0) return null;

            // Only the marks that exist now can belong to operations in this snapshot; a mark added afterwards
            // belongs to a delete still queued and must survive the flush.
            var batch = new BulkBatch(_queuedMode!, [.. _bulkOperations], new(_bulkOperationMetadata), [.. _bulkPendingDeletes], _inFlight.Select(batch => batch.Completion.Task).ToArray(), new HashSet<WriteModel<BsonDocument>>(_guardedBulkUpserts))
            {
                Collection = Collection
            };
            ClearBulkOperations();
            _inFlight.Add(batch);
            return batch;
        }
    }

    async Task<IEnumerable<FailedPartition>> WriteBatch(BulkBatch batch, CancellationToken cancellationToken)
    {
        var remainingIndexes = Enumerable.Range(0, batch.Operations.Count).ToList();
        while (true)
        {
            // Checked before every send, as a rejection in an earlier batch or an earlier part of this one can refuse what follows.
            remainingIndexes = WithoutRefused(batch, remainingIndexes);
            if (remainingIndexes.Count == 0) break;

            var remaining = remainingIndexes.ConvertAll(index => batch.Operations[index]);
            try
            {
                cancellationToken.ThrowIfCancellationRequested();
                await batch.TimeMode.Writes.BulkWrite(batch.Collection ?? Collection, remaining, batch.GuardedUpserts, cancellationToken).WaitAsync(cancellationToken);
                break;
            }
            catch (MongoBulkWriteException<BsonDocument> ex)
            {
                if (await FindChangedTimeFormat(batch, ex, cancellationToken) is { } format)
                {
                    FailFromRefusedOperation(batch, ex, SkipResubmitted(batch, ex, remaining, remainingIndexes).Indexes, format);
                    break;
                }

                var resumeFrom = ResumeAfterFailure(batch, ex, remaining, remainingIndexes);
                if (resumeFrom is null)
                {
                    break;
                }

                remainingIndexes = resumeFrom;
            }
            catch (MongoBulkWriteException ex)
            {
                if (await FindChangedTimeFormat(batch, ex, cancellationToken) is { } format)
                {
                    FailFromRefusedOperation(batch, ex, remainingIndexes, format);
                    break;
                }

                var reasons = ReportBulkWriteErrors(ex, remainingIndexes, batch);
                FailOperations(batch, remainingIndexes, _noOperations, reasons, ex.WriteConcernError is not null);
                break;
            }
        }

        lock (_bulkLock)
        {
            return EarliestOfEachPartition(FailuresOfOperations(batch).Concat(batch.RefusedEvents));
        }
    }

    /// <summary>
    /// Finds the format of the container again after a write it may have refused for holding another one.
    /// </summary>
    /// <param name="batch">The batch that was written.</param>
    /// <param name="exception">The failure the server reported.</param>
    /// <param name="cancellationToken">Stops the wait for the answer.</param>
    /// <returns>The format the container holds now; null when the failure is to be handled as any other.</returns>
    async Task<TimeOfDayFormat?> FindChangedTimeFormat(BulkBatch batch, MongoBulkWriteException exception, CancellationToken cancellationToken)
    {
        if (TimeModes is not { } modes || !TimeFormatRefusal.IsRefusal(exception)) return null;

        try
        {
            Task<TimeOfDayFormat?> lookup;
            lock (_bulkLock)
            {
                // The current route cannot explain a refusal from another container.
                if (batch.Collection is { } target &&
                    (collections is SinkCollections { ReplayWasRefused: true } || !Equals(target.CollectionNamespace, Collection.CollectionNamespace)))
                {
                    return null;
                }

                // Only ask the server. CaptureMode and DrainBulk would wait for this batch.
                lookup = modes.FindFormatAgain().AsTask();
            }

            var format = await lookup.WaitAsync(cancellationToken);
            return format == batch.TimeMode.Format ? null : format;
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            // The failure of the write is what gets reported; this one only says why the format stays unknown.
            logger.TimeFormatNotFoundAfterRefusal(readModel.Identifier, error.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// Records the refused operation and every one after it as failed. Nothing is sent again: the operations were made
    /// for a format the container no longer holds.
    /// </summary>
    /// <param name="batch">The batch that was refused.</param>
    /// <param name="exception">The failure the server reported.</param>
    /// <param name="sentIndexes">The index in the batch of each operation that was sent.</param>
    /// <param name="format">The format the container holds now.</param>
    void FailFromRefusedOperation(BulkBatch batch, MongoBulkWriteException exception, List<int> sentIndexes, TimeOfDayFormat format)
    {
        ReportBulkWriteErrors(exception, sentIndexes, batch);
        var reason = $"MongoDB refused the write, as the container now holds times of day as {format} and not as {batch.TimeMode.Format}; the partition is retried";
        var failedOffset = exception.WriteErrors.Count > 0 ? exception.WriteErrors[0].Index : 0;
        if (failedOffset < 0 || failedOffset >= sentIndexes.Count) failedOffset = 0;

        FailOperations(
            batch,
            [.. sentIndexes.Skip(failedOffset)],
            _noOperations,
            new(new Dictionary<int, string>(), reason),
            exception.WriteConcernError is not null);
    }

    /// <summary>
    /// Drops what was committed before the failing request was submitted. The write seam may already have committed a
    /// prefix and rejected a guarded upsert before a later request failed. Driver error indexes then belong to that
    /// resubmitted suffix.
    /// </summary>
    /// <param name="batch">The batch being written.</param>
    /// <param name="exception">The failure the server reported.</param>
    /// <param name="remaining">The operations that were sent.</param>
    /// <param name="remainingIndexes">The index in the batch of each operation that was sent.</param>
    /// <returns>The operations still to be judged, and their indexes in the batch.</returns>
    static (List<WriteModel<BsonDocument>> Operations, List<int> Indexes) SkipResubmitted(
        BulkBatch batch,
        MongoBulkWriteException<BsonDocument> exception,
        List<WriteModel<BsonDocument>> remaining,
        List<int> remainingIndexes)
    {
        if (batch.GuardedUpserts.Count > 0 && exception.Result?.ProcessedRequests.Count > 0)
        {
            var skipped = remaining.IndexOf(exception.Result.ProcessedRequests[0]);
            if (skipped > 0)
            {
                return (remaining.Skip(skipped).ToList(), remainingIndexes.Skip(skipped).ToList());
            }
        }

        return (remaining, remainingIndexes);
    }

    /// <summary>
    /// Records the failure of an ordered bulk write and works out which operations can still be written.
    /// </summary>
    /// <returns>The indexes still to write, or null when the write cannot be resumed.</returns>
    List<int>? ResumeAfterFailure(
        BulkBatch batch,
        MongoBulkWriteException<BsonDocument> exception,
        List<WriteModel<BsonDocument>> remaining,
        List<int> remainingIndexes)
    {
        (remaining, remainingIndexes) = SkipResubmitted(batch, exception, remaining, remainingIndexes);
        var reasons = ReportBulkWriteErrors(exception, remainingIndexes, batch);

        if (!CanResumeAfter(exception, remaining))
        {
            FailOperations(batch, remainingIndexes, _noOperations, reasons, exception.WriteConcernError is not null);
            return null;
        }

        var failedOffset = exception.WriteErrors[0].Index;
        List<int> unsent = [.. remainingIndexes.Skip(failedOffset + 1)];
        FailOperations(batch, [remainingIndexes[failedOffset]], unsent, reasons);

        // The observer will replay a failed partition from its earliest failed sequence number.
        // Do not write any later changes for that partition ahead of the replayed change.
        // An event that is named is dropped as a whole by the next send instead.
        return unsent
            .Where(index => !batch.Metadata.TryGetValue(index, out var metadata) ||
                metadata.Event is not null ||
                !batch.FailedPartitions.ContainsKey((null, metadata.EventSourceId)))
            .ToList();
    }

    static bool CanResumeAfter(MongoBulkWriteException<BsonDocument> exception, List<WriteModel<BsonDocument>> remaining)
    {
        // ProcessedRequests includes the failed request, not just the successful writes.
        // An ordered write can resume only when it identifies an exact processed prefix and
        // an unprocessed suffix. A write concern error leaves the outcome uncertain.
        if (exception.WriteConcernError is not null || exception.WriteErrors.Count != 1)
        {
            return false;
        }

        if (exception.Result?.IsAcknowledged != true)
        {
            return false;
        }

        var failedIndex = exception.WriteErrors[0].Index;
        if (failedIndex < 0 || failedIndex >= remaining.Count)
        {
            return false;
        }

        var processed = exception.Result.ProcessedRequests;
        if (processed.Count != failedIndex + 1)
        {
            return false;
        }

        return processed.SequenceEqual(remaining.Take(processed.Count)) &&
            exception.UnprocessedRequests.SequenceEqual(remaining.Skip(processed.Count));
    }

    static void AddFailedPartitions(
        IEnumerable<int> indexes,
        Dictionary<int, BulkOperationMetadata> metadata,
        Dictionary<(ProjectionId? Owner, Key Partition), (EventSequenceNumber RetryStart, string Reason, bool OutcomeUnknown)> failedPartitions,
        BulkWriteFailureReasons reasons,
        bool outcomeUnknown = false)
    {
        foreach (var index in indexes)
        {
            if (!metadata.TryGetValue(index, out var operationMetadata))
            {
                continue;
            }

            var key = (operationMetadata.Event?.Owner, operationMetadata.EventSourceId);
            var hasExisting = failedPartitions.TryGetValue(key, out var existing);
            var unknown = outcomeUnknown || (hasExisting && existing.OutcomeUnknown);
            if (!hasExisting || operationMetadata.RetryStart.Value < existing.RetryStart.Value)
            {
                failedPartitions[key] = (operationMetadata.RetryStart, reasons.For(index), unknown);
            }
            else if (unknown && hasExisting)
            {
                failedPartitions[key] = existing with { OutcomeUnknown = true };
            }
        }
    }

    /// <summary>
    /// Logs every error a bulk write reported and describes them so they can travel with the failed partitions.
    /// </summary>
    /// <param name="exception">The <see cref="MongoBulkWriteException"/> the write raised.</param>
    /// <param name="remainingIndexes">Indexes into the flushed batch of the operations that were sent, in the order they were sent.</param>
    /// <param name="batch">The collection, partitions and retry positions of the write.</param>
    /// <returns>The <see cref="BulkWriteFailureReasons"/> for the write.</returns>
    /// <remarks>
    /// Only codes and the server's messages are used. The error details document and the exception itself are left
    /// out, because both can echo the document being written.
    /// </remarks>
    BulkWriteFailureReasons ReportBulkWriteErrors(
        MongoBulkWriteException exception,
        List<int> remainingIndexes,
        BulkBatch batch)
    {
        var collection = (batch.Collection ?? Collection).CollectionNamespace?.CollectionName ?? readModel.ContainerName.Value;
        var byOperation = new Dictionary<int, string>();
        var first = string.Empty;

        foreach (var error in exception.WriteErrors)
        {
            var (operationIndex, reason) = ReportWriteError(collection, error, remainingIndexes, batch.Metadata);
            byOperation.TryAdd(operationIndex, reason);
            if (first.Length == 0)
            {
                first = reason;
            }
        }

        var concernReason = ReportWriteConcernError(collection, exception, remainingIndexes.Count);
        if (first.Length == 0 && concernReason is not null)
        {
            first = concernReason;
        }

        return new(byOperation, first);
    }

    (int OperationIndex, string Reason) ReportWriteError(
        string collection,
        BulkWriteError error,
        List<int> remainingIndexes,
        Dictionary<int, BulkOperationMetadata> metadata)
    {
        var operationIndex = error.Index >= 0 && error.Index < remainingIndexes.Count ? remainingIndexes[error.Index] : -1;
        var partition = metadata.TryGetValue(operationIndex, out var operation) ? operation.EventSourceId.Value.ToString() ?? string.Empty : string.Empty;
        logger.BulkWriteErrorOccurred(collection, readModel.Identifier, partition, operationIndex, error.Code, error.Category, error.Message);

        return (operationIndex, $"MongoDB write error {error.Code} ({error.Category}): {error.Message}");
    }

    string? ReportWriteConcernError(string collection, MongoBulkWriteException exception, int remainingCount)
    {
        if (exception.WriteConcernError is not { } writeConcernError)
        {
            return null;
        }

        logger.BulkWriteConcernErrorOccurred(collection, readModel.Identifier, writeConcernError.Code, writeConcernError.CodeName, writeConcernError.Message, remainingCount);
        return $"MongoDB write concern error {writeConcernError.Code} ({writeConcernError.CodeName}): {writeConcernError.Message}";
    }

    static int EstimateOperationSize(WriteModel<BsonDocument> operation)
    {
        // Rough estimate: most operations are less than 10KB
        // For more accurate sizing, we could serialize the operation, but that's expensive
        // These values are conservative estimates based on typical document sizes
        const int EstimatedUpdateSize = 5000;   // Typical update operations with nested documents
        const int EstimatedDeleteSize = 500;    // Delete operations are much smaller
        const int DefaultEstimatedSize = 1024;  // Fallback for unknown operation types

        return operation switch
        {
            UpdateOneModel<BsonDocument> => EstimatedUpdateSize,
            DeleteOneModel<BsonDocument> => EstimatedDeleteSize,
            _ => DefaultEstimatedSize
        };
    }

    async Task RemoveChildrenFromAll(IChangeset<AppendedEvent, ExpandoObject> changeset, SinkTimeMode timeMode)
    {
        foreach (var childRemoved in changeset.Changes.OfType<ChildRemovedFromAll>())
        {
            await RemoveChildFromAll(childRemoved, timeMode);
        }
    }

    async Task RemoveChildFromAll(ChildRemovedFromAll childRemoved, SinkTimeMode timeMode)
    {
        var (path, arrayFilters, filter) = BuildChildPath(childRemoved.ChildrenProperty.Segments.ToArray());

        var identifiedByProperty = childRemoved.IdentifiedByProperty.ToMongoDB();
        var identifierPath = childRemoved.ChildrenProperty + childRemoved.IdentifiedByProperty;
        var childFilter = ChildIdentifierFilter.Matching(identifiedByProperty, childRemoved.Key, timeMode.Converter, identifierPath);
        var update = Builders<BsonDocument>.Update.PullFilter(string.Join('.', path), childFilter);
        filter = Builders<BsonDocument>.Filter.And(filter, ChildHolderFilter(childRemoved, timeMode));
        await DirectWritesFor(timeMode).UpdateManyAsync(filter, update, new UpdateOptions { ArrayFilters = arrayFilters.Count == 0 ? null : arrayFilters });

        if (_isBulkMode && !_bulkStateCache.IsEmpty)
        {
            lock (_bulkLock)
            {
                // Dirty parents own queued writes that MongoDB cannot answer yet; preserve their state in place.
                foreach (var (cacheKey, state) in _bulkStateCache)
                {
                    if (CachedChildRemoval.Remove(state, childRemoved, timeMode.Format))
                    {
                        _bulkCacheUsage.Record(cacheKey, state);
                    }
                }
            }
        }
    }

    static FilterDefinition<BsonDocument> ChildHolderFilter(ChildRemovedFromAll childRemoved, SinkTimeMode timeMode)
    {
        var names = childRemoved.ChildrenProperty.Segments.Concat(childRemoved.IdentifiedByProperty.Segments)
            .Select(segment => segment.Value.ToMongoDBPropertyName());
        var identifierPath = childRemoved.ChildrenProperty + childRemoved.IdentifiedByProperty;
        return ChildIdentifierFilter.MatchingInRoot(string.Join('.', names), childRemoved.Key, timeMode.Converter, identifierPath);
    }

    static (List<string> Path, List<BsonDocumentArrayFilterDefinition<BsonDocument>> ArrayFilters, FilterDefinition<BsonDocument> Filter) BuildChildPath(IPropertyPathSegment[] segments)
    {
        var names = segments.Select(segment => segment.Value.ToMongoDBPropertyName()).ToArray();
        var path = new List<string>();
        var arrayFilters = new List<BsonDocumentArrayFilterDefinition<BsonDocument>>();
        var filter = Builders<BsonDocument>.Filter.Empty;

        for (var index = 0; index < segments.Length; index++)
        {
            path.Add(names[index]);
            if (segments[index] is not ArrayProperty || index == segments.Length - 1)
            {
                continue;
            }

            if (arrayFilters.Count == 0)
            {
                filter = Builders<BsonDocument>.Filter.Type(string.Join('.', names.Take(index + 1)), BsonType.Array);
            }

            // Each parent element must contain the next array. Missing/null branches are skipped rather
            // than making MongoDB reject the positional update for the entire document.
            var nextArray = FindNextArray(segments, index);
            var identifier = $"a{index}";
            var nextArrayPath = string.Join('.', names.Skip(index + 1).Take(nextArray - index));
            arrayFilters.Add(new BsonDocumentArrayFilterDefinition<BsonDocument>(new BsonDocument($"{identifier}.{nextArrayPath}", new BsonDocument("$type", "array"))));
            path.Add($"$[{identifier}]");
        }

        if (arrayFilters.Count == 0)
        {
            filter = Builders<BsonDocument>.Filter.Type(string.Join('.', path), BsonType.Array);
        }

        return (path, arrayFilters, filter);
    }

    static int FindNextArray(IPropertyPathSegment[] segments, int index)
    {
        var nextArray = index + 1;
        while (nextArray < segments.Length - 1 && segments[nextArray] is not ArrayProperty)
        {
            nextArray++;
        }

        return nextArray;
    }

    IMongoCollection<BsonDocument> Collection => collections.GetCollection();

    SinkTimeMode CurrentMode => TimeModes?.Current ?? _fixedMode;

    async ValueTask<SinkTimeMode> CaptureMode()
    {
        if (TimeModes is not { } modes) return _fixedMode;

        var timeMode = await modes.Capture();
        if (timeMode.Format != _stateMode) await SwitchState(timeMode);

        return timeMode;
    }

    /// <summary>
    /// Captures the mode for an operation on the read model itself, which holds its own format while a replay fills the shadow.
    /// </summary>
    /// <param name="createMissing">Whether to create a missing container during a replay when text is requested.</param>
    /// <returns>The mode. What the bulk window holds belongs to the shadow then, so its state keeps its own mode.</returns>
    async ValueTask<SinkTimeMode> CapturePrimaryMode(bool createMissing = false)
    {
        if (TimeModes is not { } modes) return _fixedMode;

        return modes.RoutesToPrimary ? await CaptureMode() : await modes.CapturePrimary(createMissing);
    }

    async Task SwitchState(SinkTimeMode timeMode)
    {
        while (true)
        {
            // Outcomes stay in the ledger, for whoever flushes or ends the window.
            await DrainBulk();
            lock (_bulkLock)
            {
                // What was queued or detached while draining is drained too, before the state describing it is dropped.
                if (_stateMode == timeMode.Format) return;
                if (_bulkOperations.Count > 0 || _inFlight.Count > 0) continue;

                ClearBulkState();
                _bulkChildIndex = new(timeMode.Format);
                _pagePrefetch = new(timeMode.Converter);
                _stateMode = timeMode.Format;
                return;
            }
        }
    }

    SinkMultiDocumentWrites DirectWritesFor(SinkTimeMode timeMode) => _directWrites.GetOrAdd(
        timeMode,
        static (mode, sink) => new(sink.Collections, mode.Writes, sink.ClearPage),
        (Collections: collections, ClearPage: (Action)ClearPrefetchPage));

    /// <summary>
    /// The reasons a bulk write failed: the error for each operation the server rejected, and the first error
    /// reported, which stands in for operations that were not written because of it.
    /// </summary>
    /// <param name="ByOperation">The reason for each rejected operation, by its index in the flushed batch.</param>
    /// <param name="First">The first error the write reported.</param>
    sealed record BulkWriteFailureReasons(IReadOnlyDictionary<int, string> ByOperation, string First)
    {
        public string For(int operationIndex) => ByOperation.TryGetValue(operationIndex, out var reason) ? reason : First;
    }

    sealed record SinkWriteOptions(
        SinkTimeMode TimeMode,
        SinkWriteMode Mode,
        EventSequenceNumber RetryStart,
        HashSet<BulkBatch>? DrainedBatches = null,
        Key? Partition = null,
        PageOperations? Page = null,
        QueuedEvent? Event = null)
    {
        /// <summary>
        /// Gets whether the write was planned for the queue of the window. Decided once, before the write is planned.
        /// </summary>
        public bool Queues { get; init; }

        public bool IsImmediate => DrainedBatches is not null;

        public Key PartitionOr(Key key) => Partition ?? key;

        public bool CanBuffer(bool isBulkMode) => isBulkMode && !IsImmediate && Page is null;
    }

    sealed record WritePlan(
        FilterDefinition<BsonDocument> Filter,
        bool IsUpsert,
        bool UsesJoinTargetsOnlyFilter,
        bool ShouldSuppressRootUpdateAfterRootLevelJoin);

    sealed record UpdateWrite(
        Key Key,
        EventSequenceNumber EventSequenceNumber,
        UpdateDefinitionAndArrayFilters Converted,
        FilterDefinition<BsonDocument> Filter,
        bool IsUpsert);

    sealed record PageRequest(IMongoCollection<BsonDocument> Collection, string ContainerName, bool IsPrimary, int Skip, int Take, ReadModelInstanceVisibility Visibility);

    sealed record BulkBatch(
        SinkTimeMode TimeMode,
        List<WriteModel<BsonDocument>> Operations,
        Dictionary<int, BulkOperationMetadata> Metadata,
        KeyValuePair<string, long>[] FlushedPendingDeletes,
        Task[] Predecessors,
        IReadOnlySet<WriteModel<BsonDocument>> GuardedUpserts)
    {
        /// <summary>
        /// Gets the collection the queue belonged to when the batch detached. Page writes use the current route instead.
        /// </summary>
        public IMongoCollection<BsonDocument>? Collection { get; init; }

        public Dictionary<(ProjectionId? Owner, Key Partition), (EventSequenceNumber RetryStart, string Reason, bool OutcomeUnknown)> FailedPartitions { get; } = [];
        public List<FailedPartition> RefusedEvents { get; } = [];
        public Dictionary<(ProjectionId Owner, Key Partition), EventSequenceNumber> ClaimedFailures { get; } = [];
        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public BulkOutcome? Outcome { get; set; }

        public IEnumerable<FailedPartition> FailuresOf(Key partition) => Outcome?.Failures.Where(failure => failure.EventSourceId == partition) ?? [];
    }

    sealed record BulkOutcome(FailedPartition[] Failures, Exception? Error);

    sealed record BulkDrain(BulkBatch? Queued, BulkBatch[] Batches);

    sealed record CollectionState(bool PromotingExists, bool PrimaryExists, BsonValue? PrimaryId)
    {
        /// <summary>
        /// Gets whether a promotion is in progress: only the window between renaming the primary aside and renaming the
        /// rebuilt collection into place. A promoting collection next to an existing primary is a leftover of a
        /// promotion that never finished.
        /// </summary>
        public bool IsPromotionInProgress => !PrimaryExists && PromotingExists;
    }
}
