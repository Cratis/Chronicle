// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(SqlServerCollection.Name)]
public class and_the_key_has_another_type_than_the_column_on_sql_server(SqlServerFixture fixture) : contracts.and_the_key_has_another_type_than_the_column<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateHarness() => new() { Fixture = fixture };
}
