// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(PostgreSqlCollection.Name)]
public class when_applying_changes_exactly_once_on_postgresql(PostgreSqlFixture fixture) : when_applying_changes_exactly_once<PostgreSqlSinkHarness>
{
    [Fact]
    public async Task should_admit_the_old_event_again_when_the_ledger_is_outside_the_current_schema()
    {
        await Deliver(_sink, "R", "R", 10, Set(("x", 10)));

        // The default search path is "$user", public: this schema becomes the current one, and the ledger stays reachable in public.
        await Execute("CREATE SCHEMA postgres");
        await _sink.PrepareInitialRun();

        (await Deliver(_sink, "R", "R", 10, Set(("x", 11)))).IsSuperseded.ShouldBeFalse();
        (await Value("R")).ShouldEqual(11);
    }

    protected override PostgreSqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
