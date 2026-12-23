// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_beginning_a_replay;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_beginning_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_an_interrupted_replay_had_applied_the_event_on_postgresql(PostgreSqlFixture fixture) : Contract.and_an_interrupted_replay_had_applied_the_event<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness() => new() { Fixture = fixture };
}
