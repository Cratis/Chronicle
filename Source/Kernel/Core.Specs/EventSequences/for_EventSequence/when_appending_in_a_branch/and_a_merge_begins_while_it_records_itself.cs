// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_a_merge_begins_while_it_records_itself : given.an_event_sequence_in_a_branch
{
    Exception _error;

    void Establish() => _catalog.EnsureWritable(_scope, SequenceId).Returns(_ =>
        Task.FromException<BranchDescriptor>(new BranchIsMerging(_scope)));

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_refuse_the_append() => _error.ShouldBeOfExactType<BranchIsMerging>();
    [Fact] void should_leave_only_the_discovery_row() => StateWrites.ShouldEqual(1);
    [Fact] void should_not_write_an_event() => _appendedSequenceNumber.ShouldEqual(EventSequenceNumber.Unavailable);
}
