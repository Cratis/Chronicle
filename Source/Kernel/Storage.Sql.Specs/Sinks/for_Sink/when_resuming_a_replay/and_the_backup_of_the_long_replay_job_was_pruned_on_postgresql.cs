// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_resuming_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_backup_of_the_long_replay_job_was_pruned_on_postgresql(PostgreSqlFixture fixture) : given.a_long_postgresql_replay_job(fixture)
{
    Exception? _error;

    async Task Establish()
    {
        await Write(5);
        await Promote(FirstSiloReplay, 2);
        await _sink.Remove(FirstBackup);
    }

    async Task Because()
    {
        var secondSilo = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => secondSilo.ResumeReplay(SecondSiloReplay));
    }

    [Fact] void should_not_refuse_the_resume() => _error.ShouldBeNull();
}
