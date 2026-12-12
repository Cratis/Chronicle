// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Concepts.Branches.for_BranchForkPoint;

public class when_getting_the_fork_points_of_an_origin : Specification
{
    static readonly DateTimeOffset _now = new(2026, 5, 4, 12, 0, 0, TimeSpan.Zero);
    static readonly BranchLease _lease = new(TimeSpan.FromHours(1), TimeSpan.FromHours(1));
    BranchDescriptor _ofMain;
    BranchDescriptor _ofStaging;
    BranchDescriptor _discarded;
    BranchDescriptor _staging;
    BranchForkPoints _ofMainOrigin;
    BranchForkPoints _ofStagingOrigin;

    void Establish()
    {
        _ofMain = BranchDescriptor.ForBranch("Simulation", "of-main", BranchOrigin.Main, 10UL, [], _lease, _now);
        _ofStaging = BranchDescriptor.ForBranch("Simulation", "of-staging", "Staging", 3UL, [], _lease, _now, 12UL);
        _discarded = BranchDescriptor.ForBranch("Simulation", "discarded", BranchOrigin.Main, 1UL, [], _lease, _now) with { Status = BranchStatus.Discarded };
        _staging = BranchDescriptor.ForRehearsal("Staging", false, _now);
    }

    void Because()
    {
        BranchDescriptor[] catalog = [_ofMain, _ofStaging, _discarded, _staging];
        _ofMainOrigin = BranchForkPoint.For("tenant-a", catalog, BranchOrigin.Main);
        _ofStagingOrigin = BranchForkPoint.For("tenant-a", catalog, "staging");
    }

    [Fact] void should_give_main_its_own_branches_at_their_fork_point_and_the_branches_of_rehearsals_at_main_s_tail_when_they_started() =>
        _ofMainOrigin.All.ShouldContainOnly([
            new BranchForkPoint(BranchScope.For("tenant-a", _ofMain), 10UL, false),
            new BranchForkPoint(BranchScope.For("tenant-a", _ofStaging), 12UL, true)]);

    [Fact] void should_give_the_rehearsal_only_its_own_branches_at_their_fork_point() =>
        _ofStagingOrigin.All.ShouldContainOnly([new BranchForkPoint(BranchScope.For("tenant-a", _ofStaging), 3UL, false)]);
}
