// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Sql.Sinks;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class and_cancellation_arrives_before_the_tags_are_written(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    Exception _failure;
    int _eventsAtCancellation;
    (int Events, int Tags) _counts;

    async Task Because()
    {
        using var cancellation = new CancellationTokenSource();
        using var host = CreateHost(new CancelWhenSavingTags(cancellation, count => _eventsAtCancellation = count));
        _failure = await Catch.Exception(() => ((EventSequenceStorage)host.Open()).AppendBatch(Batch, false, cancellationToken: cancellation.Token));
        _counts = await ReadCounts(host);
    }

    [Fact] void should_have_written_the_events_inside_the_transaction_before_cancellation() => _eventsAtCancellation.ShouldEqual(Batch.Count);
    [Fact] void should_propagate_cancellation() => (_failure is OperationCanceledException).ShouldBeTrue();
    [Fact] void should_roll_back_every_event_and_tag() => _counts.ShouldEqual((0, 0));

    sealed class CancelWhenSavingTags(CancellationTokenSource cancellation, Action<int> observeEvents) : SaveChangesInterceptor
    {
        public override async ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            observeEvents(await ((EventSequenceDbContext)eventData.Context!).Events.CountAsync(cancellationToken));
            await cancellation.CancelAsync();
            return result;
        }
    }
}
