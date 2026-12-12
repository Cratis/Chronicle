// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

[Collection(SqlServerCollection.Name)]
public class when_ensuring_the_correlation_index_on_sql_server(SqlServerFixture fixture) : given.a_sql_server_correlation_sequence(fixture)
{
    const string KeyColumn = "SELECT CONCAT('computed:', is_persisted) AS Value FROM sys.computed_columns WHERE object_id = OBJECT_ID('{table}') AND name = 'CorrelationIdKey'";
    const string IndexKey = "SELECT c.name AS Value FROM sys.indexes i JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id" +
        " JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id WHERE i.object_id = OBJECT_ID('{table}') AND i.name = 'IX_{table}_correlationId'";

    CorrelationId _first = CorrelationId.New();
    CorrelationId _second = CorrelationId.New();
    readonly string _longA = new string('a', 64) + "-first";
    readonly string _longB = new string('a', 64) + "-second";
    bool _firstEnsure;
    bool _secondEnsure;
    string[] _column = [];
    string[] _indexKey = [];
    ulong _countBefore;
    ulong _countAfter;
    int _longABefore;
    int _longBBefore;
    int _longAAfter;
    int _longBAfter;
    ulong _countAfterAppend;
    string[] _selectAll = [];

    async Task Because()
    {
        await Append(1, _first);
        await Append(2, _first);
        await Append(3, _second);
        await using var context = _host!.CreateContext();
        context.Events.Add(new EventEntry { SequenceNumber = 10, CorrelationId = _longA, Content = "{}" });
        context.Events.Add(new EventEntry { SequenceNumber = 11, CorrelationId = _longB, Content = "{}" });
        await context.SaveChangesAsync();

        _countBefore = (await _storage.GetCountMatching(new() { CorrelationId = _first })).Value;
        _longABefore = await Matching(context, _longA);
        _longBBefore = await Matching(context, _longB);

        _firstEnsure = await Ensure(context, offline: true);
        _secondEnsure = await Ensure(context, offline: false);
        _column = await Catalog(context, KeyColumn);
        _indexKey = await Catalog(context, IndexKey);

        _countAfter = (await _storage.GetCountMatching(new() { CorrelationId = _first })).Value;
        _longAAfter = await Matching(context, _longA);
        _longBAfter = await Matching(context, _longB);

        // The writer's explicit-column INSERT must keep working with the computed column and index in place.
        await Append(4, _first);
        _countAfterAppend = (await _storage.GetCountMatching(new() { CorrelationId = _first })).Value;
        _selectAll = await Catalog(context, "SELECT CAST(COUNT(*) AS nvarchar(20)) AS Value FROM (SELECT * FROM [{table}]) AS everything");
    }

    [Fact] void should_have_ensured_offline() => _firstEnsure.ShouldBeTrue();
    [Fact] void should_have_ensured_again_without_change() => _secondEnsure.ShouldBeTrue();
    [Fact] void should_add_a_computed_column_that_is_not_persisted() => Assert.Equal(["computed:0"], _column);
    [Fact] void should_index_the_computed_column() => Assert.Equal(["CorrelationIdKey"], _indexKey);
    [Fact] void should_find_the_same_events_before_and_after_the_index_exists() => (_countBefore, _countAfter).ShouldEqual((2UL, 2UL));
    [Fact] void should_match_only_the_exact_long_correlation_id_before_the_index_exists() => (_longABefore, _longBBefore).ShouldEqual((1, 1));
    [Fact] void should_match_only_the_exact_long_correlation_id_after_the_index_exists() => (_longAAfter, _longBAfter).ShouldEqual((1, 1));
    [Fact] void should_append_and_read_back_with_the_index_in_place() => _countAfterAppend.ShouldEqual(3UL);
    [Fact] void should_read_every_column_of_the_table() => Assert.Equal(["6"], _selectAll);

    static Task<int> Matching(EventSequenceDbContext context, string correlationId) =>
        context.Events.WhereCorrelation(context, correlationId).CountAsync();
}
