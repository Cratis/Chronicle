// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class with_a_fully_populated_event(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    string _efRow;
    string _copiedRow;
    (int Events, int Tags) _counts;
    DateTimeOffset _occurred;

    async Task Establish()
    {
        using var ef = CreateHost();
        await ((IEventPublicationStorage)ef.Open()).AppendManyWithIdentities([Batch[0]]);
        _efRow = await ReadFirst(ef);

        // Require the database to receive this batch through COPY, not an EF INSERT fallback.
        await using var context = Host.CreateContext();
        var sql = $"""
            ALTER TABLE "{context.TableName}" ADD CHECK (starts_with(current_query(), 'COPY ')) NOT VALID
            """;
        await context.Database.ExecuteSqlRawAsync(sql);
    }

    async Task Because()
    {
        var result = await Storage.AppendManyWithIdentities(Batch);
        _occurred = result.GetResult().First().Context.Occurred;
        _copiedRow = await ReadFirst(Host);
        _counts = await ReadCounts();
    }

    static async Task<string> ReadFirst(given.EventSequenceStorageHost host)
    {
        await using var context = host.CreateContext();
        return JsonSerializer.Serialize(await context.Events.AsNoTracking().SingleAsync(entry => entry.SequenceNumber == 1));
    }

    [Fact] void should_read_back_every_ef_written_column() => _copiedRow.ShouldEqual(_efRow);
    [Fact] void should_commit_every_event_and_its_named_tags() => _counts.ShouldEqual((Batch.Count, Batch.Count));
    [Fact] void should_return_the_same_microsecond_precision_as_the_database() => _occurred.ShouldEqual(Batch[0].Occurred.AddTicks(-7));
}
