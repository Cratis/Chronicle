// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_ending_a_replay;

[Collection(SqlServerCollection.Name)]
public class and_no_other_read_model_owns_its_replay_table_on_sql_server(SqlServerFixture fixture) : and_no_other_read_model_owns_its_replay_table<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateProviderHarness() => new() { Fixture = fixture };
}
