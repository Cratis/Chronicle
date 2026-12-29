// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many;

[Collection(PostgreSqlCollection.Name)]
public class and_the_connection_is_lost_before_the_commit_on_postgresql(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    readonly given.FailingBatch _failing = new(new NpgsqlException("Connection lost", new IOException()));
    bool _success;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _success = (await _storage.AppendMany([EventAt(0), EventAt(1)])).IsSuccess;

    [Fact] void should_try_again() => _failing.Saves.ShouldEqual(2);
    [Fact] void should_succeed() => _success.ShouldBeTrue();
    [Fact] async Task should_store_the_events_once() => (await CountEvents()).ShouldEqual(2);
}
