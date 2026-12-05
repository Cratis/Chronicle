// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_using_an_alias_of_a_well_known_sequence;

public class and_appending_through_an_inbox_variant : given.an_event_sequence_aliasing_a_well_known_sequence
{
    Exception _error;

    protected override EventSequenceId SequenceId => "ínbox-stóre";

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<ReservedEventSequenceName>();
    [Fact] void should_not_open_sequence_storage() => _namespaceStorage.DidNotReceive().GetEventSequence(Arg.Any<EventSequenceId>());
    [Fact] void should_not_create_indexes() => _eventSequenceStorage.DidNotReceive().EnsureIndexes();
}
