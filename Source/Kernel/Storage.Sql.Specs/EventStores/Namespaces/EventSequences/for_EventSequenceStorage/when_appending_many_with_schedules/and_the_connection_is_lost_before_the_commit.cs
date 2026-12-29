// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Cratis.Monads;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

[Collection(PostgreSqlCollection.Name)]
public class and_the_connection_is_lost_before_the_commit(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    readonly given.FailingBatch _failing = new(new NpgsqlException("Connection lost", new IOException()));
    Result<AppendedWithSchedules, AppendWithSchedulesFailure> _result;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _result = await _storage.AppendManyWithSchedules([EventAt(0)], [Schedule("trial:vessel-1")]);

    [Fact] void should_save_the_batch_again() => _failing.Saves.ShouldEqual(2);
    [Fact] void should_report_the_schedule_once() => _result.GetResult().Schedules.Select(_ => _.Outcome).ShouldEqual([ScheduleOutcome.Scheduled]);
    [Fact] async Task should_append_the_event_once() => (await CountEvents()).ShouldEqual(1);
    [Fact] async Task should_schedule_the_append_once() => (await Scheduled("trial:vessel-1"))!.Revision.ShouldEqual(1L);
}
