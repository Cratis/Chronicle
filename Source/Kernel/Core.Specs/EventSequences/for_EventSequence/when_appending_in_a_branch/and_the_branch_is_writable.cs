// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class and_the_branch_is_writable : given.an_event_sequence_in_a_branch
{
    AppendResult _result;

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_number_the_event_after_the_fork_point() => _appendedSequenceNumber.Value.ShouldEqual(_forkPoint.Value + 1);
    [Fact] void should_record_the_fork_point_as_watermark() => Concepts.Branches.BranchProvenance.WatermarkOf(_appendedCausation).ShouldEqual(_forkPoint);
    [Fact] void should_record_the_branch_it_was_appended_in() => Concepts.Branches.BranchProvenance.AppendedIn(_appendedCausation).ShouldEqual(new Concepts.Branches.BranchReference(_branch.Name, _branch.Id));
    [Fact] void should_ask_the_branch_catalog_with_the_scope() => _catalog.Received().EnsureWritable(_scope, SequenceId);
}
