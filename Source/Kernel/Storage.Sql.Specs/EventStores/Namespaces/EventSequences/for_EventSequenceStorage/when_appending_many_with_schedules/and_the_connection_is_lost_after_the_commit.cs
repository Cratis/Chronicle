// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many_with_schedules;

[Collection(PostgreSqlCollection.Name)]
public class and_the_connection_is_lost_after_the_commit(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    readonly given.FailingBatch _failing = new(new NpgsqlException("Connection lost", new IOException()), afterCommit: true);
    Exception _failure;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _failure = await Catch.Exception(() => _storage.AppendManyWithSchedules([EventAt(0)], [Schedule("trial:vessel-1")]));

    [Fact] void should_not_claim_that_nothing_was_committed() => _failure.ShouldBeOfExactType<NpgsqlException>();
    [Fact] void should_not_save_the_batch_again() => _failing.Saves.ShouldEqual(1);
    [Fact] async Task should_keep_the_event() => (await CountEvents()).ShouldEqual(1);
}
