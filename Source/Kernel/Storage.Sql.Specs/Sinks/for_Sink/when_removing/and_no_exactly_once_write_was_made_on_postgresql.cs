// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_removing;

[Collection(PostgreSqlCollection.Name)]
public class and_no_exactly_once_write_was_made_on_postgresql(PostgreSqlFixture fixture) : and_no_exactly_once_write_was_made<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateSqlHarness() => new() { Fixture = fixture };
}
