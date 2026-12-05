// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_using_an_alias_of_a_well_known_sequence;

public class and_a_mutation_was_interrupted : given.an_event_sequence_aliasing_a_well_known_sequence
{
    protected override EventSequenceMutationEpoch InitialMutationEpoch => 5UL;

    [Fact] void should_not_write_the_settled_epoch() => StateWrites.ShouldEqual(0);
}
