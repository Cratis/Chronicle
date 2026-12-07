// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_no_other_read_model_owns_its_replay_table_on_postgresql(PostgreSqlFixture fixture) : and_no_other_read_model_owns_its_replay_table<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateProviderHarness() => new() { Fixture = fixture };
}
