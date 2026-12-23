// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_long_replay_already_promoted_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    Exception? _error;
    int? _live;
    int? _backup;

    protected override int Length => 60;

    async Task Establish()
    {
        await Write(5);
        await Replay(2, FirstBackup);
    }

    async Task Because()
    {
        var restarted = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => restarted.EndReplay(FirstReplay));
        _live = await LiveCount();
        _backup = await CountInBackup(FirstBackup);
    }

    [Fact] void should_finish_without_error() => _error.ShouldBeNull();
    [Fact] void should_keep_the_promoted_rows() => _live.ShouldEqual(2);
    [Fact] void should_keep_the_backup() => _backup.ShouldEqual(5);
}
