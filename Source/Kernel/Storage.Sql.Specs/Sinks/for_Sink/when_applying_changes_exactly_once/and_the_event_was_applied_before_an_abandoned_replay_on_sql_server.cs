// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Contract = Cratis.Chronicle.Storage.Sinks.for_ISink.when_applying_changes_exactly_once;

namespace Cratis.Chronicle.Storage.Sql.Sinks.for_Sink.when_applying_changes_exactly_once;

[Collection(SqlServerCollection.Name)]
public class and_the_event_was_applied_before_an_abandoned_replay_on_sql_server(SqlServerFixture fixture) : Contract.and_the_event_was_applied_before_an_abandoned_replay<SqlServerSinkHarness>
{
    protected override SqlServerSinkHarness CreateHarness() => new() { Fixture = fixture };
}
