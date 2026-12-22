// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_preparing_an_initial_run;

[Collection(SqlServerCollection.Name)]
public class and_the_positions_table_does_not_exist_on_sql_server(SqlServerFixture fixture) : and_the_positions_table_does_not_exist<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateSqlHarness() => new() { Fixture = fixture };
}
