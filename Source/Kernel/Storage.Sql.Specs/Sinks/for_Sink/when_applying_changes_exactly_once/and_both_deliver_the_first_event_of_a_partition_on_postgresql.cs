// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(PostgreSqlCollection.Name)]
public class and_both_deliver_the_first_event_of_a_partition_on_postgresql(PostgreSqlFixture fixture) : and_both_deliver_the_first_event_of_a_partition<PostgreSqlSinkHarness>
{
    protected override PostgreSqlSinkHarness CreateHarness(SqlCommandCapture capture) => new() { Fixture = fixture, Interceptors = [capture] };
}
