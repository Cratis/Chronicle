// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_resolving_the_destination;

public class and_the_sequence_is_an_inbox : given.an_event_sequence
{
    AppendResult _result;

    protected override EventSequenceId SequenceId => $"{EventSequenceId.InboxPrefix}other-store";

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_append() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_ask_the_provider() => _reservedEventSequenceIds.DidNotReceiveWithAnyArgs().WellKnownDestinationOf(default!, default!, default!);
    [Fact] void should_create_indexes_at_activation() => _eventSequenceStorage.Received(1).EnsureIndexes();
}
