// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_looking_up_by_typed_key;

[Collection(SqlServerCollection.Name)]
public class and_two_event_sources_are_applied_exactly_once_on_sql_server(SqlServerFixture fixture) : contracts.and_two_event_sources_are_applied_exactly_once<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateHarness() => new() { Fixture = fixture };
}
