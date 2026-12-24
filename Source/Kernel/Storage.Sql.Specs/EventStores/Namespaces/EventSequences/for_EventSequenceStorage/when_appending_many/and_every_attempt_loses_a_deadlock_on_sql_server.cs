// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.for_SqlConnectionOpenRetry.given;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.EntityFrameworkCore.Storage;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many;

[Collection(SqlServerCollection.Name)]
public class and_every_attempt_loses_a_deadlock_on_sql_server(SqlServerFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    /// <summary>
    /// What the execution strategy throws when its last attempt loses a deadlock too.
    /// </summary>
    readonly given.FailingBatch _failing = new(new RetryLimitExceededException("Retries used up", a_sql_server_error.WithNumbers(1205)));
    Exception _failure;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _failure = await Catch.Exception(async () => await _storage.AppendMany([EventAt(0), EventAt(1)]));

    [Fact] void should_report_that_the_events_are_not_committed() => _failure.ShouldBeOfExactType<EventsNotCommitted>();
    [Fact] async Task should_not_store_any_events() => (await CountEvents()).ShouldEqual(0);
}
