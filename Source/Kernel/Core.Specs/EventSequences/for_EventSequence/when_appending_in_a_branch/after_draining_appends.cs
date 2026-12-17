// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class after_draining_appends : given.an_event_sequence_in_a_branch
{
    protected override TimeProvider EventTimeProvider => new given.EventClock();

    Exception _error;

    async Task Establish()
    {
        await AppendAnEvent();
        await _eventSequence.DrainAppends();
        _catalog.EnsureWritable(_scope, SequenceId).Returns(Task.FromException<BranchDescriptor>(new BranchIsMerging(_scope)));
    }

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_honor_the_new_write_fence() => _error.ShouldBeOfExactType<BranchIsMerging>();
}
