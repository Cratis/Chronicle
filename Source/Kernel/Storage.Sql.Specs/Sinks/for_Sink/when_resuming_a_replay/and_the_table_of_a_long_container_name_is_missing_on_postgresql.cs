// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Concepts.ReadModels;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_resuming_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_table_of_a_long_container_name_is_missing_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.an_accumulating_sql_read_model<PostgreSqlSinkHarness>
{
    static readonly string _longName = new('x', 60);
    static readonly string _earlierReplayTable = $"replay-{_longName}"[..63];
    Exception? _resumeError;
    Exception? _endError;
    int? _live;
    int? _earlierReplayCount;
    string[] _replayTables;

    protected override PostgreSqlSinkHarness CreateSqlHarness() => new() { Fixture = fixture };

    protected override ReadModelDefinition CreateReadModelDefinition() => base.CreateReadModelDefinition() with { ContainerName = _longName };

    async Task Establish()
    {
        await _sink.ApplyChanges(_key, ChangesetSettingCountTo(5), 41UL);

        // The table an earlier release left behind for a replay, under the plainly truncated name.
        await using var context = OpenInspectionContext();
#pragma warning disable EF1002 // Specification-owned identifiers.
        await context.Database.ExecuteSqlRawAsync($"CREATE TABLE \"{_earlierReplayTable}\" (LIKE \"{_longName}\" INCLUDING DEFAULTS)");
        await context.Database.ExecuteSqlRawAsync($"INSERT INTO \"{_earlierReplayTable}\" SELECT * FROM \"{_longName}\"");
        await context.Database.ExecuteSqlRawAsync($"UPDATE \"{_earlierReplayTable}\" SET count = 99");
#pragma warning restore EF1002
    }

    async Task Because()
    {
        var replay = ReplayContext() with { ContainerName = _longName, RevertContainerName = $"{_longName}-20260607110000-11111111" };
        var sink = _sqlHarness.CreateSink(CreateReadModelDefinition());

        _resumeError = await Catch.Exception(() => sink.ResumeReplay(replay));
        _endError = await Catch.Exception(() => sink.EndReplay(replay));

        var instance = await _sink.FindInPrimaryOrDefault(_key);
        _live = instance is null ? null : Convert.ToInt32(((IDictionary<string, object?>)instance)["count"], CultureInfo.InvariantCulture);
        _earlierReplayCount = await StoredCount(_earlierReplayTable);
        await using var context = OpenInspectionContext();
        _replayTables = await context.Database.SqlQuery<string>($"SELECT tablename AS \"Value\" FROM pg_tables WHERE schemaname = current_schema()")
            .Where(name => name.StartsWith("replay-"))
            .ToArrayAsync();
    }

    // Named rather than typed: the exception does not exist in the code these specifications first ran against.
    [Fact] void should_refuse_to_resume() => (_resumeError?.GetType().Name).ShouldEqual("ReplayTableIsMissing");
    [Fact] void should_refuse_to_end() => (_endError?.GetType().Name).ShouldEqual("ReplayTableIsMissing");
    [Fact] void should_keep_the_live_document() => _live.ShouldEqual(5);
    [Fact] void should_not_create_a_replay_table() => _replayTables.ShouldContainOnly(_earlierReplayTable);
    [Fact] void should_leave_the_earlier_table_untouched() => _earlierReplayCount.ShouldEqual(99);
}
