// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

[PerFactSpecificationLifecycle]
[Collection(PostgreSqlCollection.Name)]
public class when_dropping_redundant_postgresql_prefix_indexes(PostgreSqlFixture fixture) : given.a_postgresql_index_catalog(fixture)
{
    const string Tags = EventSequenceMigrator.NamedTagsTable;
    const string TagsIndex = EventSequenceMigrator.RedundantTagsIndexName;

    /// <summary>Gets the legacy name; the table name makes it exceed PostgreSQL's identifier limit, so the server truncates it.</summary>
    static string EventSourceIndex => EventSequenceMigrator.RedundantEventSourceIndexName(Table);

    [Fact]
    async Task should_create_new_tables_without_either_index()
    {
        (await Names(Table)).Length.ShouldEqual(7);
        (await Names(Tags)).ShouldNotContain(TagsIndex);
    }

    [Fact]
    async Task should_drop_both_legacy_indexes_when_their_covering_indexes_exist_and_be_idempotent()
    {
        await Execute($"CREATE INDEX {Quote(EventSourceIndex)} ON {Quote(Table)} (\"EventSourceId\")");
        await Execute($"CREATE INDEX {Quote(TagsIndex)} ON {Quote(Tags)} (\"EventSequenceId\", \"SequenceNumber\")");
        var withLegacy = (await Names(Table)).Length;

        await using var context = Context();
        (await Drop(context)).ShouldBeEmpty();
        (await Names(Table)).Length.ShouldEqual(withLegacy - 1);
        (await Names(Tags)).ShouldNotContain(TagsIndex);
        (await Drop(context)).ShouldBeEmpty();
    }

    [Theory]
    [InlineData("(\"EventSourceId\", \"Type\")")]
    [InlineData("(\"EventSourceId\") WHERE \"Type\" <> ''")]
    [InlineData("(\"EventSourceId\" DESC)")]
    public async Task should_keep_a_same_name_index_with_another_definition(string definition)
    {
        await Execute($"CREATE INDEX {Quote(EventSourceIndex)} ON {Quote(Table)} {definition}");
        var before = await Names(Table);

        await using var context = Context();
        (await Drop(context)).ShouldBeEmpty();

        Assert.Equal(before, await Names(Table));
    }

    [Fact]
    async Task should_keep_the_event_source_index_when_the_parent_history_index_is_missing()
    {
        await Execute($"CREATE INDEX {Quote(EventSourceIndex)} ON {Quote(Table)} (\"EventSourceId\")");
        await Execute($"DROP INDEX {Quote(EventSequenceMigrator.ParentHistoryIndexName(Table))}");
        var before = await Names(Table);

        await using var context = Context();
        (await Drop(context)).ShouldBeEmpty();

        Assert.Equal(before, await Names(Table));
    }

    static Task<IReadOnlyList<string>> Drop(EventSequenceDbContext context) =>
        EventSequenceMigrator.DropRedundantPrefixIndexes(context, eventSource: true, tags: true, NullLogger<EventSequenceMigrator>.Instance, CancellationToken.None);

    async Task<string[]> Names(string table)
    {
        await using var context = Context();
        return await context.Database.SqlQueryRaw<string>(
            "SELECT indexname AS \"Value\" FROM pg_indexes WHERE schemaname = current_schema() AND tablename = @table ORDER BY indexname",
            new NpgsqlParameter(nameof(table), table)).ToArrayAsync();
    }
}
