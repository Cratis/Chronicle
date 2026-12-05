// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resolving_the_destination;

public class and_the_sequence_is_ordinary : given.an_event_sequence
{
    readonly List<AppendResult> _results = [];
    protected override EventSequenceId SequenceId => "orders";

    async Task Because()
    {
        _results.Add(await AppendAnEvent());
        _results.Add(await AppendAnEvent());
    }

    [Fact] void should_append_every_time() => _results.ShouldEachConformTo(result => result.IsSuccess);
    [Fact] void should_ask_the_provider_once() => _reservedEventSequenceIds.Received(1).WellKnownDestinationOf(EventStore, EventStoreNamespace, SequenceId);
    [Fact] void should_create_indexes_once() => _eventSequenceStorage.Received(1).EnsureIndexes();
}
