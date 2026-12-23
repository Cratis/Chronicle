// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

[Collection(PostgreSqlCollection.Name)]
public class and_saving_fails_before_the_commit(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    readonly given.FailingBatch _failing = new(new InvalidOperationException());
    Exception _failure;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _failure = await Catch.Exception(() => _storage.AppendManyWithSchedules([EventAt(0)], [Schedule("trial:vessel-1")]));

    [Fact] void should_report_that_the_events_were_not_committed() => _failure.ShouldBeOfExactType<EventsNotCommitted>();
    [Fact] async Task should_append_nothing() => (await CountEvents()).ShouldEqual(0);
    [Fact] async Task should_schedule_nothing() => (await Scheduled("trial:vessel-1")).ShouldBeNull();
}
