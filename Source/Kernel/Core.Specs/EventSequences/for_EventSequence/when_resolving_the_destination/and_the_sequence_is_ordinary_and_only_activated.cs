// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resolving_the_destination;

public class and_the_sequence_is_ordinary_and_only_activated : given.an_event_sequence
{
    protected override EventSequenceId SequenceId => "orders";

    [Fact] void should_not_create_indexes() => _eventSequenceStorage.DidNotReceive().EnsureIndexes();
    [Fact] void should_not_ask_the_provider() => _reservedEventSequenceIds.DidNotReceiveWithAnyArgs().WellKnownDestinationOf(default!, default!, default!);
}
