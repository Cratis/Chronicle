// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Branches.for_RunsInBranchAttribute;

public class when_checking_whether_a_reactor_runs_in_a_branch : Specification
{
    [RunsInBranch("Simulation")]
    [RunsInBranch("Forecast")]
    class OptedIn;

    class NotOptedIn;

    [Fact] void should_run_in_a_branch_it_opted_in_for() => RunsInBranchAttribute.RunsIn(typeof(OptedIn), "Simulation").ShouldBeTrue();
    [Fact] void should_run_in_every_branch_it_opted_in_for() => RunsInBranchAttribute.RunsIn(typeof(OptedIn), "Forecast").ShouldBeTrue();
    [Fact] void should_not_run_in_another_branch() => RunsInBranchAttribute.RunsIn(typeof(OptedIn), "Other").ShouldBeFalse();
    [Fact] void should_not_run_in_a_branch_without_opting_in() => RunsInBranchAttribute.RunsIn(typeof(NotOptedIn), "Simulation").ShouldBeFalse();
}
