// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Connections;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces;
using Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.ReadModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;
using SqlSink = Cratis.Chronicle.Storage.Sql.Sinks.Sink;

namespace Cratis.Chronicle.Storage.Sql.Sinks;

/// <summary>
/// Runs the shared <see cref="ISink"/> contract against the SQL sink on PostgreSQL, where constraint names are
/// unique across a schema rather than per table as they are on SQLite.
/// </summary>
/// <remarks>
/// The fixture is a property rather than a constructor argument because the contract creates the harness
/// itself; a case needing the container overrides that and hands one over. Every harness gets a database of
/// its own in the fixture's container, dropped again when the harness is disposed. Tables are created through
/// the real <see cref="ReadModelMigrator"/>, as in production. Container names must keep their replay, backup
/// and shadow table names within PostgreSQL's 63 bytes (48 bytes or less); longer ones fail in the migrator
/// (issue #4340).
/// </remarks>
public class PostgreSqlSinkHarness : ISqlSinkHarness
{
    ReadModelMigrator? _migrator;
    ReadModelDefinition? _definition;

    /// <summary>
    /// Gets or sets the <see cref="PostgreSqlFixture"/> supplying the container.
    /// </summary>
    public PostgreSqlFixture? Fixture { get; set; }

    /// <summary>
    /// Gets options appended to the connection string of the database, such as the session time zone.
    /// </summary>
    public string ConnectionOptions { get; init; } = string.Empty;

    /// <summary>
    /// Gets the connection string for the database the sink writes to.
    /// </summary>
    public string ConnectionString { get; private set; } = string.Empty;

    /// <inheritdoc/>
    public ReadActivity Reads { get; } = new();

    /// <inheritdoc/>
    public Func<Task<IEnumerable<ReadModelDefinition>>>? RegisteredReadModels { get; set; }

    /// <summary>
    /// Gets interceptors for deterministic faults during replay promotion.
    /// </summary>
    public IEnumerable<IInterceptor> Interceptors { get; init; } = [];

    /// <summary>
    /// Gets a hook that adjusts the context options, such as installing an execution strategy that retries.
    /// </summary>
    public Action<DbContextOptionsBuilder<ReadModelDbContext>>? ConfigureOptions { get; init; }

    /// <summary>
    /// Gets how live queries are woken by a change instead of polling, or null to poll every 50 milliseconds.
    /// </summary>
    public LiveQueryPushOptions? Push { get; init; }

    /// <summary>
    /// Gets the logger for index diagnostics.
    /// </summary>
    public ILogger<SqlSink> Logger { get; init; } = Substitute.For<ILogger<SqlSink>>();

    /// <summary>
    /// Gets the cluster compatibility check for creating PostgreSQL DateTime columns.
    /// </summary>
    public IPostgreSqlDateTimeColumnGate? DateTimeColumnGate { get; init; }

    ReadModelMigrator Migrator => _migrator ??= new(
        DateTimeColumnGate,
        new RecordingTableMigrator<ReadModelDbContext>(
            new TableMigrator<ReadModelDbContext>(Substitute.For<ILogger<TableMigrator<ReadModelDbContext>>>()),
            () => Interceptors.OfType<SqlCommandCapture>().FirstOrDefault()),
        Substitute.For<ILogger<ReadModelMigrator>>());

    /// <inheritdoc/>
    public ISink CreateSink(ReadModelDefinition definition)
    {
        if (ConnectionString.Length == 0)
        {
            ConnectionString = Fixture!.CreateDatabase().GetAwaiter().GetResult() + ConnectionOptions;
        }

        _definition = definition;
        var database = Substitute.For<IDatabase>();
        database.LiveQueryPollingInterval.Returns(Push is null ? TimeSpan.FromMilliseconds(50) : Push.SafetyPollInterval);
        database.LiveQueryPush.Returns(Push);
        database.ReadModelTable(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<ProjectedColumn>>(), Arg.Any<ConnectionPurpose>(), Arg.Any<SinkProvenanceTarget?>())
            .Returns(callInfo => OpenTable(callInfo.ArgAt<string>(2), callInfo.ArgAt<IReadOnlyList<ProjectedColumn>>(3)));
        database.ExistingReadModelTable(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<string>(), Arg.Any<IReadOnlyList<ProjectedColumn>>(), Arg.Any<SinkProvenanceTarget?>())
            .Returns(callInfo => OpenExistingTable(callInfo.ArgAt<string>(2), callInfo.ArgAt<IReadOnlyList<ProjectedColumn>>(3)));

        return new SqlSink(
            "test-event-store",
            "test-namespace",
            definition,
            database,
            new ExpandoObjectConverter(new TypeFormats()),
            new ReplayingTables(),
            Logger,
            RegisteredReadModels);
    }

    /// <summary>
    /// Creates another sink for the read model the last sink was created for, over the same database.
    /// </summary>
    /// <returns>A separate <see cref="ISink"/> instance writing to the same tables.</returns>
    public ISink CreateSinkForTheSameReadModel() => CreateSink(_definition!);

    /// <inheritdoc/>
    public void Dispose()
    {
        if (Fixture is not null && ConnectionString.Length > 0)
        {
            Fixture.DropDatabase(ConnectionString).GetAwaiter().GetResult();
        }

        GC.SuppressFinalize(this);
    }

    /// <summary>
    /// Opens a container in the sink's database, migrating its table as the real database does on every use.
    /// </summary>
    /// <param name="containerName">The name of the container.</param>
    /// <param name="columns">The columns for this read model.</param>
    /// <returns>A <see cref="DbContextScope{TDbContext}"/> for the container.</returns>
    async Task<DbContextScope<ReadModelDbContext>> OpenTable(string containerName, IReadOnlyList<ProjectedColumn> columns)
    {
        var finished = Reads.Begin();
        var context = OpenContext(containerName, columns);
        await Fixture!.Timings.Run("ef-table-ensure", context.EnsureTableExists);
        return new DbContextScope<ReadModelDbContext>(context, finished);
    }

    /// <summary>
    /// Opens a container that must already exist, as an occurrence read does: never creating the table.
    /// </summary>
    /// <param name="containerName">The name of the container.</param>
    /// <param name="columns">The columns for this read model.</param>
    /// <returns>A <see cref="DbContextScope{TDbContext}"/> for the container, or null when it does not exist.</returns>
    async Task<DbContextScope<ReadModelDbContext>?> OpenExistingTable(string containerName, IReadOnlyList<ProjectedColumn> columns)
    {
        var finished = Reads.Begin();
        var context = OpenContext(containerName, columns);
        if (await Migrator.ProbeExistingTable(containerName, context))
        {
            return new DbContextScope<ReadModelDbContext>(context, finished);
        }

        await context.DisposeAsync();
        finished();
        return null;
    }

    ReadModelDbContext OpenContext(string containerName, IReadOnlyList<ProjectedColumn> columns)
    {
        var builder = new DbContextOptionsBuilder<ReadModelDbContext>(SpecDbContextOptions.Kernel<ReadModelDbContext>(ConnectionString));
        ConfigureOptions?.Invoke(builder);
        var options = builder.AddInterceptors(Interceptors).Options;

        var fixture = Fixture!;
#pragma warning disable CA2000 // Disposed by the sink through the returned scope.
        var context = fixture.Timings.Measure("ef-context-construction", () => fixture.Track(new ReadModelDbContext(options, containerName, columns, Migrator)));
#pragma warning restore CA2000
        return context;
    }
}
