// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_getting_the_tail_sequence_number;

/// <summary>
/// An event source type with no matching events has no tail, even when the sequence contains events.
/// </summary>
/// <param name="fixture">The <see cref="ReplicaSetMongoDBFixture"/> supplying the database.</param>
[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_no_event_matches_the_filter(ReplicaSetMongoDBFixture fixture) : given.a_replica_set_event_sequence_storage(fixture)
{
    EventSequenceNumber _tail;

    async Task Establish() => await _storage.AppendMany([EventAt(EventSequenceNumber.First)]);

    async Task Because() => _tail = await _storage.GetTailSequenceNumber(eventSourceType: new EventSourceType("missing"));

    [Fact] void should_report_the_tail_as_unavailable() => _tail.ShouldEqual(EventSequenceNumber.Unavailable);
}
