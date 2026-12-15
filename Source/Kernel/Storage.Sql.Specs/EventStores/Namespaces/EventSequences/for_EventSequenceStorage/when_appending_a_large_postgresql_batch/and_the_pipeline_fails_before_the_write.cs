// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;
using NSubstitute.ExceptionExtensions;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class and_the_pipeline_fails_before_the_write(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    Exception _failure;
    (int Events, int Tags) _counts;

    void Establish() => Identities.GetFor(Batch[1].CausedByChain).ThrowsAsync(new InvalidOperationException());

    async Task Because()
    {
        _failure = await Catch.Exception(() => Storage.AppendManyWithNamedTags(Batch));
        _counts = await ReadCounts();
    }

    [Fact] void should_report_that_the_events_were_not_committed() => _failure.ShouldBeOfExactType<EventsNotCommitted>();
    [Fact] void should_leave_every_batch_event_and_tag_unwritten() => _counts.ShouldEqual((0, 0));
}
