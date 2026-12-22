// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

[Collection(SqlServerCollection.Name)]
public class and_no_exactly_once_write_was_made_on_sql_server(SqlServerFixture fixture) : and_no_exactly_once_write_was_made<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateSqlHarness() => new() { Fixture = fixture };
}
