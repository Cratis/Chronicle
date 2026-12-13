// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;

namespace Cratis.Chronicle.Concepts.Branches.for_BranchProvenance;

public class when_finding_the_branch_an_event_was_appended_in : Specification
{
    static readonly DateTimeOffset _now = DateTimeOffset.UnixEpoch;
    static readonly BranchReference _branch = new("Simulation", "run-42");

    [Fact] void should_read_back_the_branch() => BranchProvenance.AppendedIn([BranchProvenance.ForWatermark(3UL, _now), BranchProvenance.ForAppend(_branch, _now)]).ShouldEqual(_branch);
    [Fact] void should_find_no_branch_for_an_event_not_appended_in_one() => BranchProvenance.AppendedIn([BranchProvenance.ForWatermark(3UL, _now)]).ShouldBeNull();
    [Fact] void should_find_no_branch_for_a_copy_of_an_event_of_the_origin() => BranchProvenance.AppendedIn([BranchProvenance.ForAppend(_branch, _now), BranchProvenance.ForMirror(17UL, _now)]).ShouldBeNull();
    [Fact] void should_find_no_branch_when_its_identity_was_not_kept() => BranchProvenance.AppendedIn([new Causation(_now, BranchProvenance.Append, new Dictionary<string, string>())]).ShouldBeNull();
    [Fact] void should_keep_the_branch_when_causation_properties_are_omitted() => BranchProvenance.IsRetained(BranchProvenance.Append).ShouldBeTrue();
}
