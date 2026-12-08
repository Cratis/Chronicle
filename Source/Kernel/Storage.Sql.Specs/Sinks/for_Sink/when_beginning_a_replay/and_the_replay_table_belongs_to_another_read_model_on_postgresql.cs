// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_beginning_a_replay;

[Collection(PostgreSqlCollection.Name)]
public class and_the_replay_table_belongs_to_another_read_model_on_postgresql(PostgreSqlFixture fixture) : and_the_replay_table_belongs_to_another_read_model<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateProviderHarness() => new() { Fixture = fixture };
}
