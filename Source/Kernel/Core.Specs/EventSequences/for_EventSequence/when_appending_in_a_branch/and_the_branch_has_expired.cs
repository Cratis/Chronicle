// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_the_branch_has_expired : given.an_event_sequence_in_a_branch
{
    Exception _error;

    void Establish() => _catalog.EnsureWritable(Arg.Any<BranchScope>(), Arg.Any<EventSequenceId>()).Returns<BranchDescriptor>(_ => throw new BranchIsReadOnly("Simulation", "run-1", BranchStatus.Expired));

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_refuse_the_append() => _error.ShouldBeOfExactType<BranchIsReadOnly>();
    [Fact] void should_not_store_anything() => _appendedSequenceNumber.ShouldEqual(Concepts.Events.EventSequenceNumber.Unavailable);
}
