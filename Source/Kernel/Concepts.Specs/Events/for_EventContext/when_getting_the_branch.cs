// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Concepts.Events.for_EventContext;

public class when_getting_the_branch : Specification
{
    static readonly BranchReference _branch = new("Simulation", "run-42");
    static readonly EventContext _appendedInTheBranch = EventContext.Empty with
    {
        Causation = [BranchProvenance.ForWatermark(3UL, DateTimeOffset.UnixEpoch), BranchProvenance.ForAppend(_branch, DateTimeOffset.UnixEpoch)]
    };

    [Fact] void should_be_the_branch_the_event_was_appended_in() => _appendedInTheBranch.Branch.ShouldEqual(_branch);
    [Fact] void should_be_none_for_an_event_not_appended_in_a_branch() => EventContext.Empty.Branch.ShouldBeNull();
    [Fact] void should_be_the_branch_given() => (_appendedInTheBranch with { Branch = new BranchReference("Other", "run-7") }).Branch.ShouldEqual(new BranchReference("Other", "run-7"));
    [Fact] void should_be_none_once_the_record_of_the_branch_is_left_out() => (_appendedInTheBranch with { Causation = [] }).Branch.ShouldBeNull();
}
