// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_using_an_alias_of_a_well_known_sequence;

public class and_appending_an_import_chunk : given.an_event_sequence_aliasing_a_well_known_sequence
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.AppendImportChunk(ImportId.New(), 0, EventSequenceNumber.First, false, []));

    [Fact] void should_refuse_the_write() => _error.ShouldBeOfExactType<ReservedEventSequenceName>();
    [Fact] void should_not_open_sequence_storage() => _namespaceStorage.DidNotReceive().GetEventSequence(Arg.Any<EventSequenceId>());
    [Fact] void should_not_write_state() => StateWrites.ShouldEqual(0);
}
