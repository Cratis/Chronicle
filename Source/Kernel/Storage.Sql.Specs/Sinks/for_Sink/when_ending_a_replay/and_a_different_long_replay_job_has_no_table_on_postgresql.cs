// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_a_different_long_replay_job_has_no_table_on_postgresql(PostgreSqlFixture fixture) : for_Sink.given.a_long_postgresql_replay_job(fixture)
{
    Exception? _error;

    async Task Establish()
    {
        await Write(5);
        await Promote(FirstSiloReplay, 2);
    }

    async Task Because()
    {
        var secondSilo = _sqlHarness.CreateSink(CreateReadModelDefinition());
        _error = await Catch.Exception(() => secondSilo.EndReplay(SecondSiloReplay with { ReplayJobId = Guid.NewGuid() }));
    }

    [Fact] void should_refuse_the_missing_replay() => _error.ShouldBeOfExactType<ReplayTableIsMissing>();
}
