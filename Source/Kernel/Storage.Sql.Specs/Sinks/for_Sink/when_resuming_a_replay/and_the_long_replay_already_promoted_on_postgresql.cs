// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_resuming_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_long_replay_already_promoted_on_postgresql(PostgreSqlFixture fixture) : given.a_postgresql_read_model_with_a_long_container_name(fixture)
{
    Exception? _error;

    protected override int Length => 60;

    async Task Establish()
    {
        await Write(5);
        await Replay(2, FirstBackup);
    }

    async Task Because()
    {
        var restarted = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => restarted.ResumeReplay(FirstReplay));
    }

    [Fact] void should_not_refuse_the_resume() => _error.ShouldBeNull();
}
