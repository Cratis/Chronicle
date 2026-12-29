// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many_with_identities;

[Collection(PostgreSqlCollection.Name)]
public class and_one_event_has_none_and_the_connection_is_lost_after_the_commit_on_postgresql(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    readonly given.FailingBatch _failing = new(new TimeoutException(), afterCommit: true);
    Exception _failure;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _failure = await Catch.Exception(async () => await _storage.AppendManyWithIdentities([EventAt(0) with { Identity = new EventPublication("one", "intent") }, EventAt(1)]));

    [Fact] void should_report_the_lost_connection() => _failure.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_save_once() => _failing.Saves.ShouldEqual(1);
    [Fact] async Task should_keep_the_events() => (await CountEvents()).ShouldEqual(2);
}
