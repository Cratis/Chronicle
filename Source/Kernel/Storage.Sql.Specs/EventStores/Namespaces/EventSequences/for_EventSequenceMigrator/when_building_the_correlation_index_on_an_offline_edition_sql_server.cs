// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceMigrator;

public class when_building_the_correlation_index_on_an_offline_edition_sql_server(SqlServerFixture fixture) : given.a_sql_server_correlation_sequence(fixture)
{
    const string IndexCount = "SELECT CAST(COUNT(*) AS nvarchar(10)) AS Value FROM sys.indexes WHERE object_id = OBJECT_ID('{table}') AND name = 'IX_{table}_correlationId'";
    const EventSequenceMigrator.SqlServerIndexBuild Offline = EventSequenceMigrator.SqlServerIndexBuild.Offline;

    bool _emptyAtRuntime;
    string[] _afterEmpty = [];
    bool _populatedAtRuntime;
    string[] _afterPopulatedAtRuntime = [];
    bool _populatedOffline;
    string[] _afterPopulatedOffline = [];

    async Task Because()
    {
        await using var context = _host!.CreateContext();
        _emptyAtRuntime = await Ensure(context, offline: false, Offline);
        _afterEmpty = await Catalog(context, IndexCount);
        await Drop(context);

        await Append(1, CorrelationId.New());
        _populatedAtRuntime = await Ensure(context, offline: false, Offline);
        _afterPopulatedAtRuntime = await Catalog(context, IndexCount);

        _populatedOffline = await Ensure(context, offline: true, Offline);
        _afterPopulatedOffline = await Catalog(context, IndexCount);
    }

    [Fact] void should_build_for_an_empty_table_at_runtime() => (_emptyAtRuntime, _afterEmpty).ShouldEqual((true, ["1"]));
    [Fact] void should_leave_a_populated_table_pending_at_runtime() => (_populatedAtRuntime, _afterPopulatedAtRuntime).ShouldEqual((false, ["0"]));
    [Fact] void should_build_for_a_populated_table_when_offline() => (_populatedOffline, _afterPopulatedOffline).ShouldEqual((true, ["1"]));

#pragma warning disable EF1002 // The names are the spec's own table and index identifiers.
    static Task Drop(EventSequenceDbContext context) =>
        context.Database.ExecuteSqlRawAsync($"DROP INDEX [IX_{context.TableName}_correlationId] ON [{context.TableName}]");
#pragma warning restore EF1002
}
