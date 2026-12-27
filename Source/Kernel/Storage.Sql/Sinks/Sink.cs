// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Diagnostics.CodeAnalysis;
using System.Dynamic;
using System.Linq.Expressions;
using System.Reactive.Linq;
using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Arc.Connections;
using Cratis.Arc.EntityFrameworkCore;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Cratis.Monads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using static Cratis.Chronicle.Storage.Sql.Sinks.ChildCollectionRemovals;
using static Cratis.Chronicle.Storage.Sql.Sinks.JsonColumnDocuments;
using static Cratis.Chronicle.Storage.Sql.Sinks.JsonColumnSearch;

#pragma warning disable SA1202 // Private helpers grouped next to the public methods they back.
#pragma warning disable SA1204 // Static helpers grouped at the bottom for readability.

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// SQL implementation of <see cref="ISink"/> backed by a per-read-model table whose column shape is
/// derived from the read model's <see cref="JsonSchema"/>: each leaf
/// property becomes a real typed column, collections and nested objects become a single JSON column
/// (<c language="csharp">jsonb</c> on PostgreSQL, <c language="csharp">nvarchar(max)</c> on SQL Server, <c language="csharp">TEXT</c> on SQLite). Changes
/// from the projection engine are translated into per-column updates on a tracked
/// <see cref="DynamicReadModelEntity"/>; EF's change tracker turns those into <c language="csharp">UPDATE</c>s that
/// only touch the modified columns — matching MongoDB's <c language="csharp">$set</c> semantics and removing the
/// stale-snapshot overwrite class of bug that whole-document upserts suffered from.
/// </summary>
public partial class Sink : ISink, ICanReconcileIndexes, ISinkCompositeKeyLookup
{
    static readonly IEnumerable<FailedPartition> _noFailedPartitions = [];
    static readonly SinkWriteResult _appliedWrite = SinkWriteResult.Applied(_noFailedPartitions);

    /// <summary>
    /// The exception type suffixes and message fragments identifying a unique constraint violation.
    /// SqliteException error code 19 is SQLITE_CONSTRAINT; the message names UNIQUE / PRIMARY KEY.
    /// PostgreSQL's PostgresException sets SqlState 23505; SQL Server's SqlException sets Number 2627/2601.
    /// We treat them all alike: the row already exists, the caller should retry as UPDATE.
    /// </summary>
    static readonly (string ExceptionSuffix, string[] MessageFragments)[] _uniqueViolations =
    [
        ("SqliteException", ["UNIQUE"]),
        ("PostgresException", ["duplicate key"]),
        ("SqlException", ["PRIMARY KEY", "UNIQUE KEY"])
    ];

    readonly Concepts.EventStoreName _eventStoreName;
    readonly Concepts.EventStoreNamespaceName _namespace;
    readonly IDatabase _database;
    readonly IExpandoObjectConverter _expandoObjectConverter;
    readonly JsonSchema _schema;
    readonly IReadOnlyCollection<IndexDefinition> _indexes;
    readonly ReadModelIdentifier _readModelIdentifier;
    readonly string _tableName;
    readonly bool _needsLayout;
    readonly ReplayingTables _replayingTables;
    readonly ILogger<Sink> _logger;
    readonly Func<Task<IEnumerable<ReadModelDefinition>>>? _registeredReadModels;
    readonly SqlStorageTelemetry _telemetry;
    readonly SqlCompositeKeyShadow _compositeKeyShadow;
    readonly ConcurrentDictionary<string, bool> _reportedKeyRebuildFailures = new();
    readonly object _layoutLock = new();
    IReadOnlyList<ProjectedColumn> _columns;
    Task? _layout;
    Task<bool>? _readLayout;
    bool _layoutResolvedForRead;
    LegacyCompositeKey? _compositeKey;
    string? _shortenableReplayTableName;

    /// <summary>
    /// Initializes a new instance of the <see cref="Sink"/> class.
    /// </summary>
    /// <param name="eventStoreName">The <see cref="Concepts.EventStoreName"/> the sink is for.</param>
    /// <param name="namespace">The <see cref="Concepts.EventStoreNamespaceName"/> the sink is for.</param>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/> the sink is for.</param>
    /// <param name="database">The <see cref="IDatabase"/> for accessing SQL storage.</param>
    /// <param name="expandoObjectConverter">The schema-aware <see cref="IExpandoObjectConverter"/>.</param>
    /// <param name="replayingTables">The <see cref="ReplayingTables"/> shared by every sink, telling which tables a replay is rebuilding.</param>
    public Sink(
        Concepts.EventStoreName eventStoreName,
        Concepts.EventStoreNamespaceName @namespace,
        ReadModelDefinition readModel,
        IDatabase database,
        IExpandoObjectConverter expandoObjectConverter,
        ReplayingTables replayingTables)
        : this(eventStoreName, @namespace, readModel, database, expandoObjectConverter, replayingTables, NullLogger<Sink>.Instance)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Sink"/> class with replay recovery diagnostics.
    /// </summary>
    /// <param name="eventStoreName">The event store the sink is for.</param>
    /// <param name="namespace">The namespace the sink is for.</param>
    /// <param name="readModel">The read model definition.</param>
    /// <param name="database">The database for accessing SQL storage.</param>
    /// <param name="expandoObjectConverter">The schema-aware converter.</param>
    /// <param name="replayingTables">The shared replay routing state.</param>
    /// <param name="logger">The logger for replay recovery diagnostics.</param>
    public Sink(
        Concepts.EventStoreName eventStoreName,
        Concepts.EventStoreNamespaceName @namespace,
        ReadModelDefinition readModel,
        IDatabase database,
        IExpandoObjectConverter expandoObjectConverter,
        ReplayingTables replayingTables,
        ILogger<Sink> logger)
        : this(eventStoreName, @namespace, readModel, database, expandoObjectConverter, replayingTables, logger, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="Sink"/> class with replay ownership checks.
    /// </summary>
    /// <param name="eventStoreName">The event store the sink is for.</param>
    /// <param name="namespace">The namespace the sink is for.</param>
    /// <param name="readModel">The read model definition.</param>
    /// <param name="database">The database for accessing SQL storage.</param>
    /// <param name="expandoObjectConverter">The schema-aware converter.</param>
    /// <param name="replayingTables">The shared replay routing state.</param>
    /// <param name="logger">The logger for replay recovery diagnostics.</param>
    /// <param name="registeredReadModels">Reads the event store's registered definitions at a replay transition, if supplied.</param>
    public Sink(
        Concepts.EventStoreName eventStoreName,
        Concepts.EventStoreNamespaceName @namespace,
        ReadModelDefinition readModel,
        IDatabase database,
        IExpandoObjectConverter expandoObjectConverter,
        ReplayingTables replayingTables,
        ILogger<Sink> logger,
        Func<Task<IEnumerable<ReadModelDefinition>>>? registeredReadModels)
    {
        SinkProvenanceSchema.EnsureNotReserved(readModel.ContainerName);
        _logger = logger;
        _registeredReadModels = registeredReadModels;
        _telemetry = SqlStorageTelemetry.For(database);
        _compositeKeyShadow = new(database is Database sql ? sql.MetricNames : MetricNames.Legacy);
        _replayingTables = replayingTables;
        _eventStoreName = eventStoreName;
        _namespace = @namespace;
        _database = database;
        _expandoObjectConverter = expandoObjectConverter;
        _schema = readModel.GetSchemaForLatestGeneration();
        _indexes = readModel.Indexes;
        _readModelIdentifier = readModel.Identifier;
        _tableName = readModel.ContainerName.Value;
        _columns = ProjectedColumns.ForSchema(_schema, _indexes);
        _compositeKey = LegacyCompositeKey.For(_schema, _columns.First(c => c.IsKey));
        _needsLayout = ReadModelKeyNames.RequiresLayoutResolution(_schema);
    }

    /// <summary>
    /// Gets or sets how the sink reads the layout of its table. Only read model schemas that spell their identifier other
    /// than <c language="csharp">Id</c> or <c language="csharp">id</c> read it, once per sink instance.
    /// </summary>
    internal Func<DatabaseFacade, DatabaseType, string, Task<TableLayout>> ReadTableLayout { get; set; } = PrimaryKeyColumns.LayoutOf;

    /// <inheritdoc/>
    public SinkTypeId TypeId => WellKnownSinkTypes.SQL;

    /// <summary>
    /// Gets the table name the projection pipeline currently reads and writes through the sink. Resolves to
    /// <c language="csharp">replay-{tableName}</c> while a replay is in progress, and to the primary table name
    /// otherwise, unless replay was refused. EndReplay swaps the two so the running system observes the rebuilt
    /// state atomically. Replay routing is shared by every sink for the table, whichever of them began or ends it.
    /// </summary>
    /// <remarks>
    /// Only the pipeline's own read-modify-write cycle follows the replay: <see cref="ApplyChanges(Key, IChangeset{AppendedEvent, ExpandoObject}, EventSequenceNumber, SinkWriteMode)"/>,
    /// the <see cref="FindOrDefault"/> that loads the state a change applies to, and the root key lookup of
    /// <see cref="TryFindRootKeyByChildValue"/>. Queries read one instance through <see cref="FindInPrimaryOrDefault"/>
    /// and collections through <see cref="QueriedTableNameFor"/>, both from the primary table, so readers keep
    /// seeing the previous state until the replay is promoted.
    /// </remarks>
    /// <exception cref="ReplayNotAdmitted">Replay routing was refused for the table.</exception>
    string ActiveTableName => _replayingTables.RoutingFor(_eventStoreName, _namespace, _tableName) switch
    {
        { State: ReplayingTables.ReplayState.Refused } => throw new ReplayNotAdmitted(_tableName),
        { ReplayTable: { } replayTable } => replayTable,
        _ => _tableName
    };

    /// <inheritdoc/>
    /// <remarks>
    /// The number counts microseconds on every database, as the sink compares stored times everywhere. PostgreSQL stores
    /// no more than that; SQL Server and SQLite store finer digits, which are left out here too.
    /// </remarks>
    public long KeptTime(object time) => JsonColumnSearch.KeptMicroseconds(time);

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindOrDefault(Key key)
    {
        var id = GetIdString(key);
        await using var scope = await OpenActiveScope();
        var entity = await scope.DbContext.Entries.AsNoTracking().FirstOrDefaultAsync(BuildIdPredicate(scope.DbContext, id));
        return entity is null ? null : MaterializeExpando(entity);
    }

    /// <inheritdoc/>
    public async Task<ExpandoObject?> FindInPrimaryOrDefault(Key key)
    {
        var id = GetIdString(key);
        await using var scope = await OpenScope(_tableName);
        var entity = await scope.DbContext.Entries.AsNoTracking().FirstOrDefaultAsync(BuildIdPredicate(scope.DbContext, id));
        return entity is null ? null : MaterializeInstance(entity);
    }

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> ApplyChanges(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber) =>
        ApplyChanges(key, changeset, eventSequenceNumber, SinkWriteMode.Always);

    /// <inheritdoc/>
    /// <remarks>
    /// <see cref="SinkWriteMode.OnlyWhenAdvancingWatermark"/> is evaluated against the entity loaded into this
    /// scope's change tracker and decided in process, so — unlike the MongoDB filter — it is a read-then-decide
    /// rather than an atomic conditional update. That is sufficient because the mode is only ever requested for a
    /// read model whose documents are keyed by event source id, and every such document is written through a
    /// single Orleans activation (the observer subscriber is partitioned by event source id, and the projection
    /// pipeline additionally stripes its read-modify-write cycle on the same key). The read-modify-write the
    /// reducer and projection pipelines already perform depends on exactly that guarantee.
    /// </remarks>
    public async Task<IEnumerable<FailedPartition>> ApplyChanges(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode) => (await ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode)).FailedPartitions;

    /// <inheritdoc/>
    public async Task<SinkWriteResult> ApplyChangesWithResult(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode)
    {
        if (mode == SinkWriteMode.GuardedUpsert && eventSequenceNumber.IsActualValue)
        {
            return SinkWriteResult.Applied(await ApplyGuardedUpsert(key, changeset, eventSequenceNumber));
        }

        if (mode == SinkWriteMode.ExactlyOnce && IsExactlyOnceWrite(changeset, eventSequenceNumber) && await CanGuaranteeExactlyOnceWrites(ExactlyOnceWrite.Document))
        {
            return await ApplyExactlyOnce(key, changeset, eventSequenceNumber);
        }

        var id = GetIdString(key);
        await using var scope = await OpenActiveScope();

        if (changeset.HasBeenRemoved())
        {
            await RemoveEntry(scope, id);
            return _appliedWrite;
        }

        if (IsMultiWrite(changeset.Changes))
        {
            return await ApplyCycle(new CycleWrite { Scope = scope, Key = key, Id = id, Changeset = changeset, SequenceNumber = eventSequenceNumber, Mode = mode });
        }

        await ApplyJoinsAndChildRemovals(scope, changeset.Changes, eventSequenceNumber, key.ArrayIndexers);

        var nonJoinedChanges = changeset.Changes
            .Where(c => c is not Joined and not ChildRemovedFromAll)
            .ToArray();
        if (nonJoinedChanges.Length == 0 || !await ShouldWriteDirectChanges(scope, id, changeset, nonJoinedChanges))
        {
            return _appliedWrite;
        }

        var entry = await GetOrAttachEntity(scope, id, key);
        if (IsSkippedByWatermark(entry, mode, eventSequenceNumber))
        {
            entry.State = EntityState.Detached;
            return SinkWriteResult.Superseded;
        }

        ApplyChangesToEntity(entry, nonJoinedChanges, key.ArrayIndexers);
        AdvanceLastHandledSequenceNumber(entry, eventSequenceNumber);
        await SaveRecoveringFromInsertRace(scope, entry, new PendingWrite(id, nonJoinedChanges, eventSequenceNumber, key.ArrayIndexers));
        await _compositeKeyShadow.Stamp(scope.DbContext, key, id, _logger);

        return _appliedWrite;
    }

    /// <inheritdoc/>
    public Task<SinkWriteResult> ApplyChangesImmediatelyWithResult(
        Key key,
        IChangeset<AppendedEvent, ExpandoObject> changeset,
        EventSequenceNumber eventSequenceNumber,
        SinkWriteMode mode) => ApplyChangesWithResult(key, changeset, eventSequenceNumber, mode);

    async Task RemoveEntry(DbContextScope<ReadModelDbContext> scope, string id)
    {
        var toRemove = await FindForWrite(scope.DbContext, id);
        if (toRemove is not null)
        {
            scope.DbContext.Entries.Remove(toRemove);
            await scope.DbContext.SaveChangesAsync();
        }
    }

    async Task ApplyJoinsAndChildRemovals(DbContextScope<ReadModelDbContext> scope, IEnumerable<Change> changes, EventSequenceNumber eventSequenceNumber, ArrayIndexers ambientIndexers)
    {
        // Composite-key design §4.1: these paths lack target key parts. Leave shadows untouched;
        // never reconstruct composite parts from ambiguous or culture-sensitive legacy ids.
        foreach (var change in changes)
        {
            switch (change)
            {
                case Joined joined:
                    await ApplyJoinedChange(scope, joined, eventSequenceNumber, ambientIndexers);
                    break;

                case ChildRemovedFromAll childRemovedFromAll:
                    await RemoveChildFromAllEntries(scope, childRemovedFromAll, eventSequenceNumber);
                    break;
            }
        }
    }

    async Task<bool> ShouldWriteDirectChanges(DbContextScope<ReadModelDbContext> scope, string id, IChangeset<AppendedEvent, ExpandoObject> changeset, Change[] nonJoinedChanges)
    {
        var joins = changeset.Changes.OfType<Joined>().ToArray();
        var onlyPropertyUpdates = nonJoinedChanges.All(c => c is PropertiesChanged<ExpandoObject>);
        if (!onlyPropertyUpdates || joins.Any(joined => joined.HasKeyedFrom))
        {
            return true;
        }

        if (joins.Any(joined => joined.ArrayIndexers.IsEmpty))
        {
            // A root join's direct all-event properties have no keyed From target. ApplyJoinedChange
            // already updated the matched rows; even an existing row at the event source id may be
            // unrelated to the join. Keep the keyed path only for a genuine From+Join event.
            return false;
        }

        if (joins.Length == 0)
        {
            return true;
        }

        // When the event was consumed by a Children Join and the only remaining changes are
        // FromEvery-style PropertiesChanged, we must not upsert a phantom row keyed on the
        // joined value (e.g. a User's GroupId becoming a fake Group). Only update if the row
        // already exists.
        return await scope.DbContext.Entries.AnyAsync(BuildIdPredicate(scope.DbContext, id));
    }

    bool IsSkippedByWatermark(EntityEntry<DynamicReadModelEntity> entry, SinkWriteMode mode, EventSequenceNumber eventSequenceNumber)
    {
        if (mode != SinkWriteMode.OnlyWhenAdvancingWatermark || !eventSequenceNumber.IsActualValue)
        {
            return false;
        }

        return !AdvancesWatermark(entry, eventSequenceNumber);
    }

    async Task SaveRecoveringFromInsertRace(DbContextScope<ReadModelDbContext> scope, EntityEntry<DynamicReadModelEntity> entry, PendingWrite write)
    {
        try
        {
            await scope.DbContext.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex) && entry.State == EntityState.Added && scope.DbContext.Database.CurrentTransaction is null)
        {
            // Lost the insert race against another concurrent ApplyChanges for the same key.
            // The row now exists; detach our Added entity, reload from DB, re-apply the changes
            // to the freshly-loaded entity, and try the save again. This matches MongoDB's
            // upsert semantics — the second write becomes an UPDATE atop the first.
            entry.State = EntityState.Detached;
            var reloaded = await FindForWrite(scope.DbContext, write.Id);
            if (reloaded is null)
            {
                throw;
            }

            var reloadedEntry = scope.DbContext.Entries.Entry(reloaded);
            ApplyChangesToEntity(reloadedEntry, write.Changes, write.ArrayIndexers);
            AdvanceLastHandledSequenceNumber(reloadedEntry, write.SequenceNumber);
            await scope.DbContext.SaveChangesAsync();
            _telemetry.RecoveredCollision("read-model");
        }
    }

    ProjectedColumn? FindColumn(string name) => _columns.FirstOrDefault(c => string.Equals(c.Name, name, StringComparison.Ordinal));

    /// <inheritdoc/>
    /// <remarks>
    /// Bulk mode is a no-op for the SQL sink: every <c language="csharp">ApplyChanges</c> call commits
    /// independently through its own <see cref="DbContext"/>. The MongoDB sink batches inside
    /// a single bulk write because the engine may dispatch <c language="csharp">ApplyChanges</c>
    /// concurrently for one sink, and a shared <see cref="DbContext"/> would corrupt EF's
    /// non-thread-safe change tracker and deadlock under load. The operational guarantee bulk
    /// existed to provide — queries keep observing the previous state until the rebuild is
    /// finished — is delivered by the replay shadow-table swap in <see cref="EndReplay"/>.
    /// </remarks>
    public Task BeginBulk() => Task.CompletedTask;

    /// <inheritdoc/>
    public Task<IEnumerable<FailedPartition>> EndBulk() => Task.FromResult<IEnumerable<FailedPartition>>([]);

    /// <inheritdoc/>
    public async Task BeginReplay(ReplayContext context)
    {
        await EnsureReplayEntryIsOwned();

        // Replay writes go to a shadow table (replay-{tableName}); the primary table is left
        // untouched so reads from the running system keep observing the previous state until
        // the swap in EndReplay. PrepareInitialRun routes through ActiveTableName, which now
        // resolves to the replay name.
        await NamePrimaryKeyAfterPrimaryTable();
        _replayingTables.Begin(_eventStoreName, _namespace, _tableName, await ReplayTableName());
        await PrepareInitialRun();
        await EnsureIndexes();
        await BeginBulk();
    }

    /// <inheritdoc/>
    /// <exception cref="ReplayTableIsMissing">The replay table of a long container name does not exist.</exception>
    public async Task ResumeReplay(ReplayContext context)
    {
        await EnsureReplayEntryIsOwned();

        // Re-enter replay mode after an interruption without wiping the replay table — it
        // already contains the work the previous run produced before it was paused.
        var replayTable = await ReplayTableName();
        if (await GetReplayTableState(context, replayTable) == ReplayTableState.Missing)
        {
            // Refused rather than left alone: a write that arrives while the replay is held would otherwise land in the live table.
            _replayingTables.Refuse(_eventStoreName, _namespace, _tableName);
            throw new ReplayTableIsMissing(_tableName, replayTable);
        }

        _replayingTables.Begin(_eventStoreName, _namespace, _tableName, replayTable);
        await EnsureIndexes();
        await BeginBulk();
    }

    /// <inheritdoc/>
    /// <exception cref="ReplayTableBecameEmpty">The rebuilt table lost its rows before a promotion attempt.</exception>
    /// <exception cref="UnverifiedReplayBackup">An existing backup cannot be distinguished from a legacy half-swap.</exception>
    /// <exception cref="ReplayTableIsMissing">The replay table of a long container name does not exist.</exception>
    public async Task<IEnumerable<FailedPartition>> EndReplay(ReplayContext context)
    {
        ReadModelDefinition[] registered;
        try
        {
            registered = await EnsureReplayTableIsOwned();
        }
        catch (ReplayTableBelongsToAnotherReadModel)
        {
            if (!_replayingTables.IsRefused(_eventStoreName, _namespace, _tableName))
            {
                _replayingTables.End(_eventStoreName, _namespace, _tableName);
            }

            throw;
        }

        // Promoting opens the replay table, which would create it and publish it as an empty rebuild.
        var replayTable = await ReplayTableName();
        var state = await GetReplayTableState(context, replayTable);
        if (state != ReplayTableState.Available)
        {
            _replayingTables.End(_eventStoreName, _namespace, _tableName);
            if (state == ReplayTableState.Completed)
            {
                // The winning silo can have a different revert name, so protect this occurrence too.
                await PerformRenameSwap(context, registered, alreadyCompleted: true);
                return _noFailedPartitions;
            }

            throw new ReplayTableIsMissing(_tableName, replayTable);
        }

        await EnsureDestinationAvailable(context.RevertContainerName);
        var failedPartitions = await EndBulk();
        try
        {
            await PerformRenameSwap(context, registered);
        }
        finally
        {
            _replayingTables.End(_eventStoreName, _namespace, _tableName);
        }

        return failedPartitions;
    }

    /// <inheritdoc/>
    public async Task LeaveReplay()
    {
        _replayingTables.End(_eventStoreName, _namespace, _tableName);
        await EndBulk();
    }

    /// <inheritdoc/>
    public Task Remove(ReadModelContainerName containerName) => RemoveContainer(containerName, refuseReplayBackup: false);

    /// <inheritdoc/>
    /// <remarks>
    /// Resolves the table as <see cref="RemoveContainer"/> does, so it is present exactly when removing the container would drop a table.
    /// </remarks>
    public async Task<ContainerPresence> GetContainerPresence(ReadModelContainerName containerName)
    {
        await EnsureDestinationAvailable(containerName);
        await using var scope = await OpenScope(_tableName);
        await scope.DbContext.EnsureReplayPromotions();
        var databaseType = scope.DbContext.Database.GetDatabaseType();
        var revertName = containerName.Value;
        var truncatedName = PrimaryKeyNames.TableIdentifier(databaseType, revertName);
        var recorded = await scope.DbContext.ReplayPromotions
            .Where(promotion => promotion.RevertContainerName == revertName)
            .Select(promotion => promotion.BackupTableName)
            .ToListAsync();

        // Recorded without a table: the replay produced nothing, or a newer replay took the name over.
        var recordedName = recorded.Find(name => name is not null);
        if (recordedName is null && recorded.Count > 0)
        {
            return ContainerPresence.Missing;
        }

        if (recorded.Count == 0 && await RevertNameReachesReadModelTable(databaseType, revertName, truncatedName))
        {
            return ContainerPresence.Missing;
        }

        var physicalName = recordedName ?? truncatedName;
        var hasRevertTable = !await BelongsToAnotherReplay(scope.DbContext, physicalName, revertName)
            && await TableExists(scope.DbContext.Database, databaseType, physicalName);
        return hasRevertTable ? ContainerPresence.Present : ContainerPresence.Missing;
    }

    /// <inheritdoc/>
    public Task RemoveForRehearsalDiscard(ReadModelContainerName containerName) => RemoveContainer(containerName, refuseReplayBackup: true);

    /// <inheritdoc/>
    public async Task PrepareInitialRun()
    {
        var table = ActiveTableName;
        await using var scope = await OpenScope(table);

        var context = scope.DbContext;
        var positions = PositionsOf(context, table);
        await context.Database.CreateExecutionStrategy().ExecuteInTransactionAsync(
            async () =>
            {
                context.ChangeTracker.Clear();
                if (HasPostgreSqlDateTimeKey(context))
                {
                    // Deleting row by row would send each key as read, so delete them in the database.
                    await context.Entries.ExecuteDeleteAsync();
                }
                else
                {
                    context.Entries.RemoveRange(context.Entries);
                    await context.SaveChangesAsync();
                }

                // What was applied before is not in the rebuilt rows, so none of it may suppress an event of the rebuild. The
                // positions go last: a write that commits in between keeps its row and loses its position, which hides nothing. The
                // first such write also creates the table, so look for it only now. A statement on a missing table would abort.
                if (await HasAppliedPositionsTable(context))
                {
                    await RootJoinPositionsFor(context, table).ExecuteDeleteAsync();
                    await positions.Clear();
                    if (string.Equals(table, _tableName, StringComparison.Ordinal))
                    {
                        await positions.ClearFromEarlierReleases();
                    }
                }
            },
            () => Task.FromResult(false));
    }

    async Task RemoveContainer(ReadModelContainerName containerName, bool refuseReplayBackup)
    {
        await EnsureDestinationAvailable(containerName);

        // Do not migrate the backup being removed: a truncated logical name may now address another
        // replay's backup. Resolve ownership through the marker table on the primary's connection.
        await using var scope = await OpenScope(_tableName);
        await scope.DbContext.EnsureReplayPromotions();
        var database = scope.DbContext.Database;
        var databaseType = database.GetDatabaseType();
        var revertName = containerName.Value;
        var truncatedName = PrimaryKeyNames.TableIdentifier(databaseType, revertName);
        var protectsMarkerlessTable = await RevertNameReachesReadModelTable(databaseType, revertName, truncatedName);
        await database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            await using var transaction = await database.BeginTransactionAsync();

            // A promotion records where it put its backup. Without a record it is where the database truncates the name to.
            var recorded = await scope.DbContext.ReplayPromotions
                .Where(promotion => promotion.RevertContainerName == revertName)
                .Select(promotion => promotion.BackupTableName)
                .ToListAsync();
            var physicalName = recorded.Find(name => name is not null) ?? truncatedName;
            var backupNameWasReused = recorded.Count > 0 && recorded.TrueForAll(name => name is null);

            // A replay that produced nothing has no backup, and a markerless name can reach a read model table.
            var reachesReadModelTable = recorded.Count == 0 && protectsMarkerlessTable;
            var belongsToAnotherReplay = await BelongsToAnotherReplay(scope.DbContext, physicalName, revertName);
            if (belongsToAnotherReplay && refuseReplayBackup)
            {
                throw new UnverifiedReplayBackup(_tableName, physicalName);
            }

            var removesTable = !belongsToAnotherReplay && !backupNameWasReused && !reachesReadModelTable;
            if (removesTable)
            {
                await DropContainerTable(scope, databaseType, physicalName);
            }

            // Retention calls Remove for each unique logical revert name, even after the read model's
            // container changes. Keep completion evidence until then, even if PostgreSQL reused the
            // physical name for a newer replay. Both operations
            // are idempotent if a commit acknowledgment is lost and the strategy repeats this body.
            await scope.DbContext.ReplayPromotions.Where(promotion => promotion.RevertContainerName == revertName).ExecuteDeleteAsync();

            // Probe the catalog after the drop, so a first write that committed before it is seen. A statement on a missing ledger would abort.
            if (removesTable && await HasAppliedPositionsTable(scope.DbContext))
            {
                await ClearDroppedTablePositions(scope.DbContext, physicalName, revertName, truncatedName);
            }

            await transaction.CommitAsync();
        });
    }

    static Task<bool> BelongsToAnotherReplay(ReadModelDbContext context, string physicalName, string revertName) =>
        context.ReplayPromotions.AnyAsync(promotion => promotion.BackupTableName == physicalName
            && promotion.RevertContainerName != revertName && promotion.RevertContainerName != ReplayPromotion.TableClaimPrefix);

    static async Task DropContainerTable(DbContextScope<ReadModelDbContext> scope, DatabaseType databaseType, string physicalName)
    {
        await ExecuteDdl(scope, BuildDropSql(scope, physicalName));
        if (databaseType == DatabaseType.PostgreSql)
        {
            var claimId = ReplayPromotion.TableClaimFor(physicalName).Id;
            await scope.DbContext.ReplayPromotions.Where(promotion => promotion.Id == claimId).ExecuteDeleteAsync();
        }
    }

    async Task<bool> RevertNameReachesReadModelTable(DatabaseType databaseType, string revertName, string truncatedName)
    {
        if (revertName != _tableName && truncatedName == PrimaryKeyNames.TableIdentifier(databaseType, _tableName))
        {
            return true;
        }

        return truncatedName != revertName && _registeredReadModels is not null
            && ReplayTableNames.PhysicalOwnerOf(_tableName, truncatedName, await _registeredReadModels()) is not null;
    }

    async Task EnsureReplayEntryIsOwned()
    {
        try
        {
            await EnsureReplayTableIsOwned();
        }
        catch (ReplayTableBelongsToAnotherReadModel)
        {
            _replayingTables.Refuse(_eventStoreName, _namespace, _tableName);
            throw;
        }
    }

    async Task<ReadModelDefinition[]> EnsureReplayTableIsOwned()
    {
        if (_registeredReadModels is null) return [];

        var registered = (await _registeredReadModels()).ToArray();
        var owner = ReplayContainerNames.OwnerOfReplayName(_tableName, _readModelIdentifier, registered)
            ?? await FindPhysicalReplayOwner(registered);
        if (owner is not null)
        {
            var replayTable = await ReplayTableName();
            _logger.RefusedReplayOfTableOwnedByAnotherReadModel(_readModelIdentifier, replayTable, owner.Identifier);
            throw new ReplayTableBelongsToAnotherReadModel(replayTable, _readModelIdentifier, owner.Identifier, owner.ContainerName);
        }

        return registered;
    }

    async Task<ReadModelDefinition?> FindPhysicalReplayOwner(ReadModelDefinition[] registered)
    {
        // A short replay name can still land on a long model's shortened replay name.
        var replayName = ReplayTableNames.For(DatabaseType.PostgreSql, _tableName);
        var candidates = replayName == ReplayContainerNames.ReplayFor(_tableName)
            ? registered.Where(model => !ReplayTableNames.FitsEveryDatabase(ReplayContainerNames.ReplayFor(model.ContainerName.Value)))
            : registered;
        var owner = ReplayTableNames.PhysicalOwnerOf(_tableName, replayName, candidates);
        if (owner is null)
        {
            return null;
        }

        // Resolve the provider only if there is a possible PostgreSQL-specific collision.
        await using var scope = await OpenScope(_tableName);
        return scope.DbContext.Database.GetDatabaseType() == DatabaseType.PostgreSql ? owner : null;
    }

    async Task<string> ReplayTableName()
    {
        // Only a name PostgreSQL would truncate depends on the database, so only that one needs a connection to decide.
        var logicalName = ReplayContainerNames.ReplayFor(_tableName);
        if (ReplayTableNames.FitsEveryDatabase(logicalName))
        {
            return logicalName;
        }

        if (_shortenableReplayTableName is null)
        {
            await using var scope = await OpenScope(_tableName);
            _shortenableReplayTableName = ReplayTableNames.For(scope.DbContext.Database.GetDatabaseType(), _tableName);
        }

        return _shortenableReplayTableName;
    }

    /// <summary>
    /// Opens a fresh scope routed at <see cref="ActiveTableName"/>. Caller owns the scope and
    /// is responsible for saving and disposing it.
    /// </summary>
    Task<DbContextScope<ReadModelDbContext>> OpenActiveScope() => OpenScope(ActiveTableName);

    /// <summary>
    /// Opens a table of the read model with the key layout the table has, resolving that layout first.
    /// </summary>
    /// <param name="table">The name of the table to open.</param>
    /// <param name="purpose">The <see cref="ConnectionPurpose"/> of the connection.</param>
    /// <returns>The scope, which the caller owns.</returns>
    async Task<DbContextScope<ReadModelDbContext>> OpenScope(string table, ConnectionPurpose purpose = ConnectionPurpose.Runtime)
    {
        await EnsureLayout();
        var scope = await _database.ReadModelTable(_eventStoreName, _namespace, table, _columns, purpose, ProvenanceTarget);
        if (purpose != ConnectionPurpose.Runtime || !HasPostgreSqlDateTimeKey(scope.DbContext))
        {
            return scope;
        }

        try
        {
            // The time zone of the session is read from an open connection. Open it here once, so that nothing blocks on it later.
            await scope.DbContext.Database.OpenConnectionAsync();
            return scope;
        }
        catch
        {
            await scope.DisposeAsync();
            throw;
        }
    }

    /// <inheritdoc/>
    public async Task<Option<Key>> TryFindRootKeyByChildValue(PropertyPath childPropertyPath, object childValue)
    {
        if (childValue is null)
        {
            return Option<Key>.None();
        }

        var pathSegments = childPropertyPath.Segments.ToArray();
        if (pathSegments.Length == 0)
        {
            return Option<Key>.None();
        }

        await EnsureLayout();
        var rootColumn = FindColumn(pathSegments[0].Value);
        var keyColumn = _columns.FirstOrDefault(c => c.IsKey);
        if (rootColumn?.IsJson != true || keyColumn is null)
        {
            return Option<Key>.None();
        }

        await using var scope = await OpenActiveScope();
        var identityPath = pathSegments.Skip(1).Select(segment => segment.Value).ToArray();
        var candidates = await CandidateDocuments(scope.DbContext, rootColumn, keyColumn, childValue, identityPath);
        foreach (var candidate in candidates)
        {
            var keyValue = ContainsChildValue(candidate.Json, pathSegments, childValue) ? candidate.Key : null;
            if (keyValue is not null)
            {
                return new Option<Key>(new Key(KeyFromStored(scope.DbContext, keyValue), ArrayIndexers.NoIndexers));
            }
        }

        return Option<Key>.None();
    }

    /// <inheritdoc/>
    public async Task<bool> HasJoinMatch(PropertyPath joinOnProperty, object joinValue)
    {
        var segments = joinOnProperty.Segments.ToArray();
        if (joinValue is null || segments.Length == 0)
        {
            return false;
        }

        await EnsureLayout();
        var rootColumn = FindColumn(segments[0].Value);
        if (rootColumn is null)
        {
            return false;
        }

        // The same candidate query and predicate the join write applies, so a scalar column matches here as it does there.
        await using var scope = await OpenActiveScope();
        var identityPath = rootColumn.IsJson ? segments.Skip(1).Select(segment => segment.Value).ToArray() : null;
        var entries = await CandidateEntries(scope.DbContext, rootColumn, joinValue, identityPath);
        return entries.Exists(entry => EntryMatchesJoin(entry, rootColumn, segments, joinValue));
    }

    /// <inheritdoc/>
    public async Task<IReadOnlyCollection<Key>> FindKeysHoldingChild(ChildRemovedFromAll childRemoved)
    {
        await EnsureLayout();
        var column = FindColumn(childRemoved.ChildrenProperty.Segments.First().Value);
        var keyColumn = _columns.FirstOrDefault(c => c.IsKey);
        if (column?.IsJson != true || keyColumn is null)
        {
            return [];
        }

        // The removal runs on a copy deserialized from the stored JSON and is never written back, so this uses
        // exactly the predicate the removal uses while leaving every stored row untouched.
        var removal = new ChildRemoval(childRemoved.ChildrenProperty.Segments.ToArray(), childRemoved.IdentifiedByProperty, childRemoved.Key);
        await using var scope = await OpenActiveScope();
        var candidates = await CandidateDocuments(scope.DbContext, column, keyColumn, childRemoved.Key, RemovalIdentityPath(removal));
        return [.. candidates
            .Where(candidate => HoldsChild(candidate.Json, removal) && candidate.Key is not null)
            .Select(candidate => new Key(KeyFromStored(scope.DbContext, candidate.Key!), ArrayIndexers.NoIndexers))];
    }

    static bool ContainsChildValue(DynamicReadModelEntity entry, ProjectedColumn rootColumn, IPropertyPathSegment[] pathSegments, object childValue) =>
        ContainsChildValue(entry[rootColumn.Name] as string, pathSegments, childValue);

    static bool ContainsChildValue(string? jsonValue, IPropertyPathSegment[] pathSegments, object childValue)
    {
        if (string.IsNullOrEmpty(jsonValue))
        {
            return false;
        }

        var collection = DeserializeJsonColumn(jsonValue);
        return collection is not null && TryFindValueInDeserialized(collection, pathSegments, 1, childValue);
    }

    /// <inheritdoc/>
    public Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        GetInstances(occurrence, skip, take, ReadModelInstanceVisibility.InitializedOnly);

    /// <inheritdoc/>
    public async Task<ReadModelInstances> GetInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        await using var scope = await OpenQueriedTable(occurrence);
        if (scope is null) return new ReadModelInstances([], 0);

        var totalCount = await VisibleInstances(scope.DbContext.Entries.AsNoTracking(), visibility).CountAsync();
        var entries = await ReadOrderedPage(scope.DbContext, skip, take, visibility);
        return new ReadModelInstances(entries.Select(MaterializeInstance), totalCount);
    }

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence = null, int skip = 0, int take = 50) =>
        ObserveInstances(occurrence, skip, take, ReadModelInstanceVisibility.InitializedOnly);

    /// <inheritdoc/>
    public IObservable<IEnumerable<ExpandoObject>> ObserveInstances(ReadModelContainerName? occurrence, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        // Watch notifies projection changes, but misses reducer writes, removals, and the replay
        // rename swap. Read stored state like other SQL live queries to observe all of these changes: woken by a
        // change to the table when the database listens for them, and polling otherwise.
        // The table is resolved on every poll rather than once for the subscription, so a subscription
        // never stays bound to a table a replay promotion has renamed away.
        async Task<IEnumerable<ObservedPage>> ReadPage()
        {
            await using var scope = await OpenQueriedTable(occurrence);
            if (scope is null) return [new ObservedPage(0, [])];

            var totalCount = await VisibleInstances(scope.DbContext.Entries.AsNoTracking(), visibility).CountAsync();
            var entries = (await ReadOrderedPage(scope.DbContext, skip, take, visibility)).ToArray();
            return [new ObservedPage(totalCount, entries)];
        }

        async Task<WatchedTable?> TableToWatch()
        {
            await using var scope = await OpenQueriedTable(occurrence);
            return scope is null ? null : WatchedTable.For(scope.DbContext, scope.DbContext.Entries.EntityType);
        }

        return LiveQuery.Observe(ReadPage, _database, "read-model-instances", ObservedPageComparer.Instance, TableToWatch)
            .Select(pages => pages.Single().Entries.Select(MaterializeInstance).ToArray().AsEnumerable())
            .Catch<IEnumerable<ExpandoObject>, Exception>(error =>
                Observable.Throw<IEnumerable<ExpandoObject>>(new FailedToObserveReadModelInstances(TypeId, _readModelIdentifier, QueriedTableNameFor(occurrence), error)));
    }

    /// <summary>
    /// Opens the table instances are read from for a query.
    /// </summary>
    /// <param name="occurrence">The explicitly requested <see cref="ReadModelContainerName"/>, if any.</param>
    /// <returns>The scope for the table, or null when an explicitly requested occurrence has no table.</returns>
    /// <remarks>Only the primary table is provisioned on read; an occurrence never creates a table or a database.</remarks>
    async Task<DbContextScope<ReadModelDbContext>?> OpenQueriedTable(ReadModelContainerName? occurrence)
    {
        var containerName = QueriedTableNameFor(occurrence);

        // Every query resolves the key layout of the primary table first, so a sink that was never initialized does not
        // read a table created in an earlier layout with the current one. Once resolved this is a field check.
        await EnsureLayoutForRead();
        if (occurrence is null || containerName == _tableName)
        {
            return await _database.ReadModelTable(_eventStoreName, _namespace, containerName, _columns, admittedTarget: ProvenanceTarget);
        }

        return await _database.ExistingReadModelTable(_eventStoreName, _namespace, containerName, _columns, ProvenanceTarget);
    }

    /// <summary>
    /// Resolves the table instances are read from for a query.
    /// </summary>
    /// <param name="occurrence">The explicitly requested <see cref="ReadModelContainerName"/>, if any.</param>
    /// <returns>The name of the table to read.</returns>
    /// <remarks>
    /// An explicit occurrence reads that specific table, such as the revert backup. Otherwise the primary table
    /// is read even while a replay is in progress: the replay rebuilds its own table and the primary one keeps
    /// the previous state until EndReplay promotes the rebuilt table, so queries never see a read model that is
    /// empty or only partly rebuilt.
    /// </remarks>
    string QueriedTableNameFor(ReadModelContainerName? occurrence) => occurrence?.Value ?? _tableName;

    static IQueryable<DynamicReadModelEntity> VisibleInstances(IQueryable<DynamicReadModelEntity> entries, ReadModelInstanceVisibility visibility) =>
        visibility == ReadModelInstanceVisibility.IncludeUninitialized
            ? entries
            : entries.Where(entity => EF.Property<bool>(entity, WellKnownProperties.ReadModelInstanceInitialized));

    async Task<List<DynamicReadModelEntity>> ReadOrderedPage(ReadModelDbContext context, int skip, int take, ReadModelInstanceVisibility visibility)
    {
        var key = _columns.First(column => column.IsKey);
        if (!UsesDecimalSortKey(context, key)) return await OrderByKey(VisibleInstances(context.Entries.AsNoTracking(), visibility)).Skip(skip).Take(take).ToListAsync();
        var shadow = SqliteDecimalSortKey.ColumnNameFor(key.Name);
        var helper = context.GetService<ISqlGenerationHelper>();
        var initialized = helper.DelimitIdentifier(WellKnownProperties.ReadModelInstanceInitialized);

        // A bare boolean term, like EF's own translation, keeps SQLite on the ordering index; an equality term
        // would select the initialized-marker index and sort every visible row before taking one page.
        var where = visibility == ReadModelInstanceVisibility.IncludeUninitialized ? string.Empty : $" WHERE t.{initialized}";
        var sql = $"SELECT t.* FROM {helper.DelimitIdentifier(context.TableName)} t{where} ORDER BY t.{helper.DelimitIdentifier(shadow)}, t.{helper.DelimitIdentifier(key.Name)} LIMIT {{0}} OFFSET {{1}}";
#pragma warning disable EF1002 // Provider-delimited identifiers only; page limits are parameters.
        return await ShadowColumns.Access(context, shadow, () => context.Entries.FromSqlRaw(sql, take, skip).AsNoTracking().ToListAsync());
#pragma warning restore EF1002
    }

    IQueryable<DynamicReadModelEntity> OrderByKey(IQueryable<DynamicReadModelEntity> entries)
    {
        var keyColumn = _columns.First(column => column.IsKey);
        var entry = Expression.Parameter(typeof(DynamicReadModelEntity), "entry");
        var key = Expression.Call(
            typeof(EF).GetMethod(nameof(EF.Property))!.MakeGenericMethod(keyColumn.ClrType),
            entry,
            Expression.Constant(keyColumn.Name));
        var selector = Expression.Lambda(key, entry);
        var orderBy = Expression.Call(
            typeof(Queryable),
            nameof(Queryable.OrderBy),
            [typeof(DynamicReadModelEntity), keyColumn.ClrType],
            entries.Expression,
            Expression.Quote(selector));
        return entries.Provider.CreateQuery<DynamicReadModelEntity>(orderBy);
    }

    async Task ApplyJoinedChange(DbContextScope<ReadModelDbContext> scope, Joined joined, EventSequenceNumber eventSequenceNumber, ArrayIndexers ambientIndexers)
    {
        var (segments, joinValue) = !joined.ArrayIndexers.IsEmpty
            ? GetChildJoinFilter(joined)
            : (joined.OnProperty.Segments.ToArray(), joined.Key);
        if (joinValue is null || segments.Length == 0)
        {
            return;
        }

        var rootColumn = FindColumn(segments[0].Value);
        if (rootColumn is null)
        {
            return;
        }

        var identityPath = rootColumn.IsJson ? segments.Skip(1).Select(segment => segment.Value).ToArray() : null;
        var useStoredKeys = HasPostgreSqlDateTimeKey(scope.DbContext);
        var entries = await CandidateEntries(scope.DbContext, rootColumn, joinValue, identityPath, tracking: !useStoredKeys);
        var matching = entries.Where(entry => EntryMatchesJoin(entry, rootColumn, segments, joinValue));
        if (useStoredKeys)
        {
            matching = TrackByStoredKey(scope.DbContext, matching).AsEnumerable();
        }

        var modified = false;
        foreach (var entry in matching)
        {
            ApplyChangesToEntity(scope.DbContext.Entries.Entry(entry), joined.Changes, ambientIndexers);
            AdvanceLastHandledSequenceNumber(scope.DbContext.Entries.Entry(entry), eventSequenceNumber);
            modified = true;
        }

        if (modified)
        {
            await scope.DbContext.SaveChangesAsync();
        }
    }

    async Task RemoveChildFromAllEntries(DbContextScope<ReadModelDbContext> scope, ChildRemovedFromAll childRemoved, EventSequenceNumber eventSequenceNumber)
    {
        var column = FindColumn(childRemoved.ChildrenProperty.Segments.First().Value);
        if (column?.IsJson != true)
        {
            return;
        }

        var removal = new ChildRemoval(childRemoved.ChildrenProperty.Segments.ToArray(), childRemoved.IdentifiedByProperty, childRemoved.Key);
        var useStoredKeys = HasPostgreSqlDateTimeKey(scope.DbContext);
        var entries = await CandidateEntries(scope.DbContext, column, childRemoved.Key, RemovalIdentityPath(removal), tracking: !useStoredKeys);
        if (useStoredKeys)
        {
            entries = TrackByStoredKey(scope.DbContext, entries.Where(entry => HoldsChild(entry[column.Name] as string, removal)));
        }

        var modified = false;
        foreach (var entry in entries)
        {
            if (!TryRemoveChildren(entry, column, removal))
            {
                continue;
            }

            var trackedEntry = scope.DbContext.Entries.Entry(entry);
            trackedEntry.Property(column.Name).IsModified = true;
            AdvanceLastHandledSequenceNumber(trackedEntry, eventSequenceNumber);
            modified = true;
        }

        if (modified)
        {
            await scope.DbContext.SaveChangesAsync();
        }
    }

    static bool TryRemoveChildren(DynamicReadModelEntity entry, ProjectedColumn column, ChildRemoval removal)
    {
        if (entry[column.Name] is not string jsonValue || string.IsNullOrEmpty(jsonValue))
        {
            return false;
        }

        var content = DeserializeJsonColumn(jsonValue);
        if (!RemoveChildrenFromPath(content, 1, removal))
        {
            return false;
        }

        entry[column.Name] = SerializeJsonColumn(content, column);
        return true;
    }

    static bool HoldsChild(string? jsonValue, ChildRemoval removal) =>
        !string.IsNullOrEmpty(jsonValue) && RemoveChildrenFromPath(DeserializeJsonColumn(jsonValue), 1, removal);

    static string[] RemovalIdentityPath(ChildRemoval removal) =>
        [.. removal.Segments.Skip(1).Concat(removal.Identifier.Segments).Select(segment => segment.Value)];

    async Task<EntityEntry<DynamicReadModelEntity>> GetOrAttachEntity(DbContextScope<ReadModelDbContext> scope, string id, Key key)
    {
        var existing = await FindForWrite(scope.DbContext, id);
        if (existing is not null)
        {
            return scope.DbContext.Entries.Entry(existing);
        }

        var fresh = new DynamicReadModelEntity();
        SeedDefaults(fresh);
        var keyColumn = _columns.FirstOrDefault(c => c.IsKey);
        if (keyColumn is not null)
        {
            // Composite keys arrive as an ExpandoObject; the table's key column is a single typed
            // value, so use the GetIdString representation that BuildIdPredicate searches by — the
            // raw ExpandoObject can't be coerced and EF would fail with InvalidCastException at
            // INSERT.
            var keyValue = key.Value is ExpandoObject ? id : key.Value;
            fresh[keyColumn.Name] = KeyColumnValues.For(keyColumn, keyValue, scope.DbContext.Database.GetDatabaseType());
        }

        scope.DbContext.Entries.Add(fresh);
        return scope.DbContext.Entries.Entry(fresh);
    }

    ExpandoObject MaterializeExpando(DynamicReadModelEntity entity) => Materialize(entity, rebuildCompositeKey: false);

    ExpandoObject MaterializeInstance(DynamicReadModelEntity entity) => Materialize(entity, rebuildCompositeKey: true);

    ExpandoObject Materialize(DynamicReadModelEntity entity, bool rebuildCompositeKey, ExpandoObject? knownKey = null)
    {
        // Build a JsonObject from the row's column values so that the schema-aware
        // IExpandoObjectConverter can reconstitute concept-typed identifiers (e.g. UserId =>
        // ConceptAs<Guid>) when materializing the read model. Without schema-driven conversion,
        // every value comes back as a plain string and downstream FindByKey calls — which use
        // .Equals on the original ConceptAs identifier — silently miss every match. Funnel the
        // raw column values through JsonSerializer to get a JsonNode-shaped JSON document that
        // matches what the converter expects to parse.
        var dict = ToJsonNodeValues(entity);
        if (knownKey is not null)
        {
            dict[_columns.First(c => c.IsKey).Name] = JsonSerializer.SerializeToNode(knownKey, ReadModelDbContext.JsonSerializerOptions);
        }
        else if (rebuildCompositeKey)
        {
            RebuildCompositeKey(dict);
        }

        var json = (JsonObject)JsonSerializer.SerializeToNode(dict, ReadModelDbContext.JsonSerializerOptions)!;
        var result = _expandoObjectConverter.ToExpandoObject(json, _schema);
        var resultDictionary = (IDictionary<string, object?>)result;
        ApplyInitializedMarker(entity, resultDictionary, dict);
        ReattachSinkOwnedValues(entity, resultDictionary);

        return result;
    }

    void RebuildCompositeKey(Dictionary<string, object?> values)
    {
        if (_compositeKey is null)
        {
            return;
        }

        var keyColumn = _columns.First(c => c.IsKey);
        if (!TryGetStoredId(values, keyColumn.Name, out var storedId))
        {
            return;
        }

        if (_compositeKey.TryRebuild(storedId, out var key, out var reason))
        {
            values[keyColumn.Name] = key;
        }
        else if (_reportedKeyRebuildFailures.TryAdd(reason, true))
        {
            _logger.CompositeKeyNotRebuilt(_tableName, reason);
        }
    }

    static bool TryGetStoredId(Dictionary<string, object?> values, string keyColumnName, [NotNullWhen(true)] out string? storedId)
    {
        storedId = null;
        return values.TryGetValue(keyColumnName, out var stored)
            && stored is JsonValue storedValue
            && storedValue.TryGetValue(out storedId);
    }

    Dictionary<string, object?> ToJsonNodeValues(DynamicReadModelEntity entity)
    {
        var dict = new Dictionary<string, object?>();
        foreach (var column in _columns)
        {
            if (!entity.TryGetValue(column.Name, out var value) || value is null)
            {
                continue;
            }

            dict[column.Name] = ToJsonNode(column, value);
        }

        return dict;
    }

    static JsonNode? ToJsonNode(ProjectedColumn column, object value)
    {
        if (column.IsJson && value is string jsonText)
        {
            return string.IsNullOrEmpty(jsonText) ? null : JsonNode.Parse(jsonText);
        }

        return JsonSerializer.SerializeToNode(value, ReadModelDbContext.JsonSerializerOptions);
    }

    void ApplyInitializedMarker(DynamicReadModelEntity entity, IDictionary<string, object?> resultDictionary, Dictionary<string, object?> presentValues)
    {
        if (!entity.TryGetValue(WellKnownProperties.ReadModelInstanceInitialized, out var initialized) || initialized is not bool isInitialized)
        {
            return;
        }

        // Schema conversion supplies CLR defaults for absent numeric properties. A placeholder must
        // retain absence so the root event can fill in the projection's initial values instead.
        if (!isInitialized)
        {
            foreach (var column in _columns.Where(column => !presentValues.ContainsKey(column.Name)))
            {
                resultDictionary.Remove(column.Name);
            }
        }

        resultDictionary[WellKnownProperties.ReadModelInstanceInitialized] = isInitialized;
    }

    static void ReattachSinkOwnedValues(DynamicReadModelEntity entity, IDictionary<string, object?> resultDictionary)
    {
        // The schema-aware conversion only carries schema-declared properties. The compliance subject is a
        // sink-owned column that lives outside the read model schema, so re-attach it onto the materialized
        // instance — both the read path (releasing PII on read) and the projection pipeline (decrypting the
        // initial state before re-encrypting) key their release off this subject; without it PII stays
        // encrypted on read and the next event double-encrypts the already-encrypted carry-over state.
        if (entity.TryGetValue(WellKnownProperties.Subject, out var subject) && subject is string subjectValue)
        {
            resultDictionary[WellKnownProperties.Subject] = subjectValue;
        }

        if (TryReadSubjects(entity) is { } subjectsDocument)
        {
            resultDictionary[WellKnownProperties.Subjects] = subjectsDocument;
        }
    }

    static ExpandoObject? TryReadSubjects(DynamicReadModelEntity entity)
    {
        if (!entity.TryGetValue(WellKnownProperties.Subjects, out var subjects) || subjects is not string { Length: > 0 } subjectsValue)
        {
            return null;
        }

        return JsonSerializer.Deserialize<ExpandoObject>(subjectsValue, ReadModelDbContext.JsonSerializerOptions);
    }

    Expression<Func<DynamicReadModelEntity, bool>> BuildIdPredicate(ReadModelDbContext context, string id) =>
        LookupById(context, id).Predicate;

    (Expression<Func<DynamicReadModelEntity, bool>> Predicate, object? Key) LookupById(ReadModelDbContext context, string id)
    {
        var keyColumn = _columns.FirstOrDefault(c => c.IsKey);
        if (keyColumn is null)
        {
            return (_ => false, null);
        }

        var name = keyColumn.Name;
        var type = Nullable.GetUnderlyingType(keyColumn.ClrType) ?? keyColumn.ClrType;
        if (type != typeof(string) &&
            KeyColumnValues.For(keyColumn, id, context.Database.GetDatabaseType()) is { } value &&
            type.IsInstanceOfType(value))
        {
            if (value is DateTime dateTime)
            {
                CheckRepeatedHour(context, keyColumn, dateTime);
            }

            return (KeyEquals(keyColumn, value), value);
        }

        return (e => (string)e[name]! == id, null);
    }

    static Expression<Func<DynamicReadModelEntity, bool>> KeyEquals(ProjectedColumn keyColumn, object value)
    {
        var entry = Expression.Parameter(typeof(DynamicReadModelEntity), "entry");
        var property = Expression.Call(typeof(EF), nameof(EF.Property), [keyColumn.ClrType], entry, Expression.Constant(keyColumn.Name));
        var parameter = (Expression)typeof(Sink).GetMethod(nameof(Captured), BindingFlags.Static | BindingFlags.NonPublic)!
            .MakeGenericMethod(keyColumn.ClrType)
            .Invoke(null, [value])!;
        return Expression.Lambda<Func<DynamicReadModelEntity, bool>>(Expression.Equal(property, parameter), entry);
    }

    /// <summary>
    /// Get a value as a captured variable, which EF Core, unlike a constant, sends as a parameter with the column's type mapping.
    /// </summary>
    /// <param name="value">The value to capture.</param>
    /// <typeparam name="T">The type of the column.</typeparam>
    /// <returns>The expression reading the captured variable.</returns>
    static Expression Captured<T>(T value)
    {
        Expression<Func<T>> capture = () => value;
        return capture.Body;
    }

    bool EntryMatchesJoin(DynamicReadModelEntity entity, ProjectedColumn rootColumn, IPropertyPathSegment[] segments, object joinValue)
    {
        if (rootColumn.IsJson)
        {
            if (entity[rootColumn.Name] is not string json || string.IsNullOrEmpty(json))
            {
                return false;
            }

            var content = DeserializeJsonColumn(json);
            return TryFindValueInDeserialized(content, segments, 1, joinValue);
        }

        if (segments.Length == 1)
        {
            var stored = entity[rootColumn.Name];
            return CompareLoose(stored, joinValue);
        }

        return false;
    }

    static (IPropertyPathSegment[] Segments, object? Value) GetChildJoinFilter(Joined joined)
    {
        var lastIndexer = joined.ArrayIndexers.All.Last();
        var combined = lastIndexer.ArrayProperty + lastIndexer.IdentifierProperty;
        return (combined.Segments.ToArray(), lastIndexer.Identifier);
    }

    static bool IsUniqueViolation(DbUpdateException ex)
    {
        var inner = ex.InnerException?.GetType().FullName ?? string.Empty;
        var message = ex.InnerException?.Message ?? string.Empty;
        return _uniqueViolations.Any(violation =>
            inner.EndsWith(violation.ExceptionSuffix, StringComparison.Ordinal) &&
            violation.MessageFragments.Any(fragment => message.Contains(fragment, StringComparison.OrdinalIgnoreCase)));
    }

    string GetIdString(Key key)
    {
        if (key.Value is null)
        {
            throw new ReadModelKeyHasNoValue(_readModelIdentifier);
        }

        if (key.Value is ExpandoObject expandoKey)
        {
            var parts = expandoKey
                .OrderBy(kv => kv.Key, LegacyCompositeKey.PartOrder)
                .Select(kv => kv.Value?.ToString() ?? string.Empty);
            return string.Join('_', parts);
        }

        return KeyColumnValues.ToText(_columns.FirstOrDefault(c => c.IsKey), key.Value);
    }

    sealed record PendingWrite(string Id, Change[] Changes, EventSequenceNumber SequenceNumber, ArrayIndexers ArrayIndexers);

    sealed record ObservedPage(long TotalCount, DynamicReadModelEntity[] Entries);

    sealed class ObservedPageComparer : IEqualityComparer<ObservedPage>
    {
        public static readonly ObservedPageComparer Instance = new();

        public bool Equals(ObservedPage? x, ObservedPage? y) =>
            ReferenceEquals(x, y) ||
            (x is not null && y is not null && x.TotalCount == y.TotalCount &&
             x.Entries.SequenceEqual(y.Entries, DynamicReadModelEntityComparer.Instance));

        public int GetHashCode(ObservedPage obj) => HashCode.Combine(obj.TotalCount, obj.Entries.Length);
    }

    sealed class DynamicReadModelEntityComparer : IEqualityComparer<DynamicReadModelEntity>
    {
        public static readonly DynamicReadModelEntityComparer Instance = new();

        public bool Equals(DynamicReadModelEntity? x, DynamicReadModelEntity? y) =>
            ReferenceEquals(x, y) ||
            (x is not null && y is not null && x.Count == y.Count &&
             x.All(column => y.TryGetValue(column.Key, out var value) && Equals(column.Value, value)));

        public int GetHashCode(DynamicReadModelEntity obj) => obj.Count;
    }
}
