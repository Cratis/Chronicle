// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

[Collection(PostgreSqlCollection.Name)]
public class and_an_interrupted_replay_begins_again_on_postgresql(PostgreSqlFixture fixture) : and_an_interrupted_replay_begins_again<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
