// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using FactAttribute = Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.given.sqlite.FactAttribute;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

[PerFactSpecificationLifecycle]
public class when_dropping_redundant_prefix_indexes : given.a_named_tag_migrator
{
    const string Tags = EventSequenceMigrator.NamedTagsTable;
    const string Legacy = EventSequenceMigrator.RedundantTagsIndexName;

    [Fact]
    async Task should_create_new_tables_without_the_tags_index_but_keep_the_event_source_index()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();

        (await IndexExists(Legacy)).ShouldBeFalse();
        (await IndexExists("IX_event-sequence_EventSourceId")).ShouldBeTrue();
    }

    [Fact]
    async Task should_drop_the_legacy_tags_index_and_be_idempotent()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\")");

        (await Drop(context)).ShouldBeEmpty();
        (await IndexExists(Legacy)).ShouldBeFalse();
        (await Drop(context)).ShouldBeEmpty();
    }

    [Fact]
    async Task should_keep_a_same_name_index_with_another_definition()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"NameHash\")");

        (await Drop(context)).ShouldBeEmpty();
        (await IndexExists(Legacy)).ShouldBeTrue();
    }

    [Theory]
    [InlineData("(\"EventSequenceId\" COLLATE NOCASE, \"SequenceNumber\")")]
    [InlineData("(\"EventSequenceId\", \"SequenceNumber\" DESC)")]
    [InlineData("(\"EventSequenceId\" COLLATE NOCASE DESC, \"SequenceNumber\")")]
    public async Task should_keep_a_same_name_index_with_another_collation_or_direction(string definition)
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" {definition}");

        (await Drop(context)).ShouldBeEmpty();
        (await IndexExists(Legacy)).ShouldBeTrue();
    }

    [Fact]
    async Task should_not_touch_a_temp_index_of_the_same_name()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\" DESC)");
        await Execute($"CREATE TEMP TABLE \"{Tags}\" (\"EventSequenceId\" TEXT, \"SequenceNumber\" INTEGER, \"Position\" INTEGER, PRIMARY KEY (\"EventSequenceId\", \"SequenceNumber\", \"Position\"))");
        await Execute($"CREATE INDEX temp.\"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\")");

        (await Drop(context)).ShouldBeEmpty();

        (await IndexExists(Legacy)).ShouldBeTrue();
        (await IndexExists(Legacy, "temp")).ShouldBeTrue();
    }

    [Fact]
    async Task should_leave_the_index_pending_at_runtime_when_the_table_has_rows_and_still_append()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\")");
        await Execute($"INSERT INTO \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\", \"Position\", \"Name\", \"Value\", \"NameHash\", \"ValueHash\", \"CratisNamedTagsVersion\") VALUES ('a', 1, 0, x'00', x'00', x'00', x'00', 1)");

        (await Drop(context, offline: false)).Single().ShouldEqual(Legacy);
        await Execute($"INSERT INTO \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\", \"Position\", \"Name\", \"Value\", \"NameHash\", \"ValueHash\", \"CratisNamedTagsVersion\") VALUES ('a', 2, 0, x'00', x'00', x'00', x'00', 1)");

        (await IndexExists(Legacy)).ShouldBeTrue();
        (await Drop(context)).ShouldBeEmpty();
        (await IndexExists(Legacy)).ShouldBeFalse();
    }

    [Fact]
    async Task should_drop_the_index_at_runtime_when_the_table_is_empty()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\")");

        (await Drop(context, offline: false)).ShouldBeEmpty();

        (await IndexExists(Legacy)).ShouldBeFalse();
    }

    [Fact]
    async Task should_drop_it_in_the_background_without_waiting_for_the_caller()
    {
        await using var context = CreateContext();
        await context.EnsureTableExists();
        await Execute($"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\")");

        await EventSequenceMigrator.QueueCorrelationIndex(context, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);

        (await IndexExists(Legacy)).ShouldBeFalse();
    }

    [Fact]
    async Task should_report_the_index_as_pending_without_failing_when_it_cannot_be_dropped()
    {
        var file = Path.Combine(Path.GetTempPath(), $"prefix-{Guid.NewGuid():N}.db");
        try
        {
            await using (var setup = new SqliteConnection($"Data Source={file}"))
            {
                await setup.OpenAsync();
                await using var command = setup.CreateCommand();
                command.CommandText = $"CREATE TABLE \"{Tags}\" (\"EventSequenceId\" TEXT, \"SequenceNumber\" INTEGER, \"Position\" INTEGER, PRIMARY KEY (\"EventSequenceId\", \"SequenceNumber\", \"Position\")); " +
                    $"CREATE INDEX \"{Legacy}\" ON \"{Tags}\" (\"EventSequenceId\", \"SequenceNumber\")";
                await command.ExecuteNonQueryAsync();
            }

            var builder = new DbContextOptionsBuilder<EventSequenceDbContext>().UseSqlite($"Data Source={file};Mode=ReadOnly;Pooling=False");
            await using var context = new EventSequenceDbContext(builder.Options, "event-sequence", Substitute.For<IEventSequenceMigrator>());

            (await Drop(context)).Single().ShouldEqual(Legacy);
            await EventSequenceMigrator.QueueCorrelationIndex(context, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            File.Delete(file);
        }
    }

    static Task<IReadOnlyList<string>> Drop(EventSequenceDbContext context, bool offline = true) =>
        EventSequenceMigrator.DropRedundantPrefixIndexes(context, eventSource: true, tags: true, offline, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);

    async Task<bool> IndexExists(string name, string schema = "main")
    {
        await using var command = _connection.CreateCommand();
#pragma warning disable CA2100 // The schema is a fixed test literal.
        command.CommandText = $"SELECT COUNT(*) FROM {schema}.sqlite_master WHERE type = 'index' AND name = @name";
#pragma warning restore CA2100
        var parameter = command.CreateParameter();
        parameter.ParameterName = "@name";
        parameter.Value = name;
        command.Parameters.Add(parameter);
        return Convert.ToInt32(await command.ExecuteScalarAsync()) > 0;
    }
}
