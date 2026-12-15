// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class and_an_event_row_is_rejected(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    Exception _failure;
    (int Events, int Tags) _counts;

    async Task Establish()
    {
        await using var context = Host.CreateContext();
        var sql = $"""ALTER TABLE "{context.TableName}" ADD CHECK ("SequenceNumber" <> 2) NOT VALID""";
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    async Task Because()
    {
        _failure = await Catch.Exception(() => Storage.AppendManyWithNamedTags(Batch));
        _counts = await ReadCounts();
    }

    [Fact] void should_surface_the_event_write_failure() => _failure.ShouldBeOfExactType<DbUpdateException>();
    [Fact] void should_roll_back_every_event_and_tag() => _counts.ShouldEqual((0, 0));
}
