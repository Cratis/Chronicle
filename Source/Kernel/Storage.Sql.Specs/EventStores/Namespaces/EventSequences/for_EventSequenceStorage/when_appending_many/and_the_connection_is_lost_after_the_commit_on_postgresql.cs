// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Npgsql;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_many;

[Collection(PostgreSqlCollection.Name)]
public class and_the_connection_is_lost_after_the_commit_on_postgresql(PostgreSqlFixture fixture) : given.a_server_storage_with_schedules(fixture.CreateDatabase, fixture.DropDatabase)
{
    readonly given.FailingBatch _failing = new(new NpgsqlException("Connection lost", new IOException()), afterCommit: true);
    Exception _failure;
    bool _reportedTaken;

    protected override IEnumerable<IInterceptor> Interceptors => [_failing];

    async Task Because() => _failure = await Catch.Exception(async () => _reportedTaken = (await _storage.AppendMany([EventAt(0), EventAt(1)])).TryGetError(out _));

    [Fact] void should_report_the_lost_connection() => _failure.ShouldBeOfExactType<NpgsqlException>();
    [Fact] void should_not_report_a_taken_sequence_number() => _reportedTaken.ShouldBeFalse();
    [Fact] async Task should_keep_the_events() => (await CountEvents()).ShouldEqual(2);
}
