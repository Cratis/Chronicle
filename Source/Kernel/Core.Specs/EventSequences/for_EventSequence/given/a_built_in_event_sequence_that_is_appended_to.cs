// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

/// <summary>
/// An event sequence with a built-in identifier, which is appended to once.
/// </summary>
public abstract class a_built_in_event_sequence_that_is_appended_to : an_event_sequence
{
    protected AppendResult _result;

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_append() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_not_ask_the_provider() => _reservedEventSequenceIds.DidNotReceiveWithAnyArgs().WellKnownDestinationOf(default!, default!, default!);
    [Fact] void should_create_indexes_at_activation() => _eventSequenceStorage.Received(1).EnsureIndexes();
}
