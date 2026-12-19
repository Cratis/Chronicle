// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_the_sequence_is_the_outbox : given.an_event_sequence_in_a_branch
{
    Exception _error;

    protected override EventSequenceId SequenceId => EventSequenceId.Outbox;

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_refuse_the_append() => _error.ShouldBeOfExactType<EventSequenceIsNotBranched>();
    [Fact] void should_not_ask_the_branch_catalog() => _catalog.DidNotReceive().EnsureWritable(Arg.Any<BranchScope>(), Arg.Any<EventSequenceId>());
    [Fact] void should_not_store_anything() => _appendedSequenceNumber.ShouldEqual(Concepts.Events.EventSequenceNumber.Unavailable);
}
