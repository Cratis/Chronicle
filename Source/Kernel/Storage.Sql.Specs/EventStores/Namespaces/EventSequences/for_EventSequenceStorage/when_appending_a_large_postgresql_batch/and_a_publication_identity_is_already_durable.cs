// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class and_a_publication_identity_is_already_durable(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    AppendManyStorageFailure _failure;
    (int Events, int Tags) _counts;

    Task Establish() => Storage.AppendManyWithIdentities([Batch[1] with { SequenceNumber = 110UL }]);

    async Task Because()
    {
        (await Storage.AppendManyWithIdentities(Batch)).TryGetError(out _failure);
        _counts = await ReadCounts();
    }

    [Fact] void should_return_the_durable_publication() => _failure.AsT1.Receipts[Batch[1].Identity!.Id].SequenceNumber.ShouldEqual((EventSequenceNumber)110UL);
    [Fact] void should_not_commit_any_new_events_or_tags() => _counts.ShouldEqual((1, 1));
}
