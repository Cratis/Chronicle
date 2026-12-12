// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using FactAttribute = Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given.sqlite.FactAttribute;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

[PerFactSpecificationLifecycle]
public class when_ensuring_the_correlation_index : given.a_named_tag_migrator
{
    const string DropIndex = "DROP INDEX \"IX_event-sequence_correlationId\"";

    [Fact]
    async Task should_index_new_and_existing_sequences_by_correlation_id()
    {
        await EnsureAfterRestart();
        (await IndexColumn()).ShouldEqual("CorrelationId");
        await Execute(DropIndex);

        await EnsureAfterRestart();
        (await IndexColumn()).ShouldEqual("CorrelationId");
        await EnsureAfterRestart();
        (await IndexColumn()).ShouldEqual("CorrelationId");
    }

    [Fact]
    async Task should_keep_an_operator_created_index_with_the_same_name()
    {
        await EnsureAfterRestart();
        await Execute(DropIndex);
        await Execute("CREATE INDEX \"IX_event-sequence_correlationId\" ON \"event-sequence\" (\"CorrelationId\") WHERE \"CorrelationId\" <> ''");

        await EnsureAfterRestart();

        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT partial FROM pragma_index_list('event-sequence') WHERE name = 'IX_event-sequence_correlationId'";
        (await command.ExecuteScalarAsync()).ShouldEqual(1L);
    }

    [Fact]
    async Task should_allow_the_first_write_when_the_optional_index_cannot_be_created()
    {
        // SQLite rejects CREATE INDEX when a table already uses the index name, even with IF NOT EXISTS.
        await Execute("CREATE TABLE \"IX_event-sequence_correlationId\" (unrelated INTEGER)");
        await using var context = CreateContext();

        await context.EnsureTableExists();
        (await PrepareCorrelationIndex(context)).ShouldBeFalse();
        await Append(context, 1);

        (await IndexColumn()).ShouldBeNull();
        (await context.Events.CountAsync()).ShouldEqual(1);
        await Execute("DROP TABLE \"IX_event-sequence_correlationId\"");
        await EnsureAfterRestart();
        (await IndexColumn()).ShouldEqual("CorrelationId");
    }

    [Fact]
    async Task should_defer_indexing_a_populated_sequence_until_offline_migration()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Append(context, 1);

        await RunQueuedIndexBuild(context);
        await Append(context, 2);

        (await IndexColumn()).ShouldBeNull();
        (await context.Events.CountAsync()).ShouldEqual(2);
        (await PrepareCorrelationIndex(context)).ShouldBeTrue();
        (await IndexColumn()).ShouldEqual("CorrelationId");
    }

    [Fact]
    async Task should_index_an_empty_sequence_in_the_background()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();

        await RunQueuedIndexBuild(context);

        (await IndexColumn()).ShouldEqual("CorrelationId");
    }

    static Task RunQueuedIndexBuild(EventSequenceDbContext context) =>
        EventSequenceMigrator.QueueCorrelationIndex(context, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);

    static Task Append(EventSequenceDbContext context, ulong sequenceNumber)
    {
        context.Events.Add(new EventEntry { SequenceNumber = sequenceNumber, CorrelationId = Guid.NewGuid().ToString(), Content = "{}" });
        return context.SaveChangesAsync();
    }

    async Task EnsureAfterRestart()
    {
        await using var context = CreateContext();
        var migrator = new TableMigrator<EventSequenceDbContext>(NullLogger<TableMigrator<EventSequenceDbContext>>.Instance);
        migrator.ClearMigrationCacheForConnectionString(context.Database.GetConnectionString()!);
        await context.EnsureTableExists();
        (await PrepareCorrelationIndex(context)).ShouldBeTrue();
    }

    static Task<bool> PrepareCorrelationIndex(EventSequenceDbContext context) =>
        EventSequenceMigrator.EnsureCorrelationIndex(context, offline: true, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);

    async Task<string?> IndexColumn()
    {
        await using var command = _connection.CreateCommand();
        command.CommandText = "SELECT name FROM pragma_index_info('IX_event-sequence_correlationId') ORDER BY seqno LIMIT 1";
        return (string?)await command.ExecuteScalarAsync();
    }
}
