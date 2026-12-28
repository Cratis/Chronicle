// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

[Collection(PostgreSqlCollection.Name)]
public class and_the_read_model_table_is_removed_on_postgresql(PostgreSqlFixture fixture) : and_the_read_model_table_is_removed<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateSqlHarness() => new() { Fixture = fixture };
}
