// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class and_a_writer_claims_a_sequence_number_after_the_check(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    DuplicateEventSequenceNumber _duplicate;
    (int Events, int Tags) _counts;

    void Establish()
    {
        // The identity lookup is after the occupied check but before the batch is sent to PostgreSQL.
        Identities.GetFor(Batch[0].CausedByChain).Returns(async _ =>
        {
            await Host.Open().AppendMany([Event(2) with { NamedTags = [] }, Event(110)]);
            return Identity.System;
        });
    }

    async Task Because()
    {
        (await Storage.AppendMany(Batch)).TryGetError(out _duplicate);
        _counts = await ReadCounts();
    }

    [Fact] void should_report_the_number_after_the_competing_writers_tail() => _duplicate.NextAvailableSequenceNumber.ShouldEqual((EventSequenceNumber)111UL);
    [Fact] void should_commit_only_the_competing_writers_events_and_tags() => _counts.ShouldEqual((2, 1));
}
