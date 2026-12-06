// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_using_an_alias_of_a_well_known_sequence;

public class and_the_constraint_index_timer_fires : given.an_event_sequence_aliasing_a_well_known_sequence
{
    Exception _error;

    protected override void ConfigureSequenceName()
    {
        base.ConfigureSequenceName();
        _stateStorage.State.SequenceNumber = 5;
        _stateStorage.State.ConstraintIndexWatermark = 1;
        _stateStorage.State.ConstraintIndexCatchUpBelow = 3;
    }

    async Task Because()
    {
        _error = await Catch.Exception(() => given.ConstraintRepairTimer.Tick(_silo));
        _error ??= await Catch.Exception(() => given.ConstraintRepairTimer.Tick(_silo));
    }

    [Fact] void should_not_fail() => _error.ShouldBeNull();
    [Fact] void should_not_open_sequence_storage() => _namespaceStorage.DidNotReceive().GetEventSequence(Arg.Any<EventSequenceId>());
    [Fact] void should_not_write_state() => StateWrites.ShouldEqual(0);
}
