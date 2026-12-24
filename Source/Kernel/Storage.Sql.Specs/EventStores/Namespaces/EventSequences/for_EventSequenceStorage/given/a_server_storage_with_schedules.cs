// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;
using Cratis.Monads;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given;

/// <summary>
/// An event sequence and its schedules on a database server, opened with the options the kernel uses, so with its retrying execution strategy.
/// </summary>
/// <param name="createDatabase">Creates the database and returns its connection string.</param>
/// <param name="dropDatabase">Drops the database with the given connection string.</param>
public abstract class a_server_storage_with_schedules(Func<Task<string>> createDatabase, Func<string, Task> dropDatabase) : Specification
{
    protected static readonly DateTimeOffset _due = DateTimeOffset.UnixEpoch.AddDays(100);
    protected EventSequenceStorage _storage;
    protected ScheduledAppendsStorage<EventSequenceDbContext> _schedules;

    readonly string _tableName = $"events_{Guid.NewGuid():N}";
    string? _connectionString;
    EventSequenceMigrator _migrator;

    async Task Establish()
    {
        _connectionString = await createDatabase();
        _migrator = new(
            new TableMigrator<EventSequenceDbContext>(Substitute.For<ILogger<TableMigrator<EventSequenceDbContext>>>()),
            Substitute.For<ILogger<EventSequenceMigrator>>());
        await using (var context = CreateContext())
        {
            await context.EnsureTableExists();

            // The schedule table belongs to the namespace migrations; here it is created from the model.
            var statements = context.Database.GenerateCreateScript()
                .Split([";", $"{Environment.NewLine}GO{Environment.NewLine}"], StringSplitOptions.RemoveEmptyEntries)
                .Where(statement => statement.Contains("ScheduledAppends", StringComparison.Ordinal));
            foreach (var statement in statements)
            {
                await context.Database.ExecuteSqlRawAsync(statement);
            }
        }

        var database = Substitute.For<IDatabase>();
        database.EventSequenceTable(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<string>()).Returns(_ => OpenScope());
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _schedules = new(OpenScope);
        _storage = new(
            "test-store",
            "test-namespace",
            _tableName,
            database,
            identities,
            Substitute.For<ILogger<EventSequenceStorage>>(),
            Substitute.For<IEventTypesStorage>(),
            new Json.ExpandoObjectConverter(new Schemas.TypeFormats()));
    }

    async Task Destroy()
    {
        if (_connectionString is not null)
        {
            await dropDatabase(_connectionString);
        }
    }

    protected virtual IEnumerable<IInterceptor> Interceptors => [];

    protected EventSequenceDbContext CreateContext() => new(
        new DbContextOptionsBuilder<EventSequenceDbContext>(SpecDbContextOptions.Kernel<EventSequenceDbContext>(_connectionString!)).AddInterceptors(Interceptors).Options,
        _tableName,
        _migrator);

    protected async Task<int> CountEvents()
    {
        await using var context = CreateContext();
        return await context.Events.CountAsync();
    }

    protected Task<ScheduledAppend?> Scheduled(string key) => _schedules.Get(_tableName, key);

    protected ScheduledAppend Schedule(string key, string fingerprint = "one") =>
        new(_tableName, key, 0, "some-source", "some-event-type+1", _due, "{\"event\":1}", fingerprint, ScheduledAppendState.Pending, _due.AddDays(-1));

    protected EventToAppendToStorage EventAt(ulong sequenceNumber) => new(
        sequenceNumber,
        EventSourceType.Default,
        "some-source",
        EventStreamType.All,
        EventStreamId.Default,
        new EventType("some-event-type", EventTypeGeneration.First),
        CorrelationId.New(),
        [],
        [],
        [],
        DateTimeOffset.UtcNow,
        new ExpandoObject(),
        EventHash.NotSet);

    protected Task<Result<AppendedEvent, DuplicateEventSequenceNumber>> AppendOne(params NamedTag[] tags)
    {
        var @event = EventAt(0);
        return _storage.Append(
            @event.SequenceNumber,
            @event.EventSourceType,
            @event.EventSourceId,
            @event.EventStreamType,
            @event.EventStreamId,
            @event.EventType,
            @event.CorrelationId,
            @event.Causation,
            @event.CausedByChain,
            @event.Tags,
            @event.Occurred,
            new Dictionary<EventTypeGeneration, ExpandoObject> { [EventTypeGeneration.First] = new() },
            new Dictionary<EventTypeGeneration, EventHash>(),
            null,
            tags);
    }

    Task<DbContextScope<EventSequenceDbContext>> OpenScope() =>
        Task.FromResult(new DbContextScope<EventSequenceDbContext>(CreateContext(), () => { }));
}
