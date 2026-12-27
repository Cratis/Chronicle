// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_TimesOfDayAsTextFloor;

public class when_checking_the_floor : Specification
{
    [Fact] void should_be_reached_when_the_host_has_no_release_service() => TimesOfDayAsTextFloor.IsReached(null).ShouldBeTrue();
    [Fact] void should_hold_back_while_a_silo_has_not_published_its_release() => Reached(new([(ClusterReleaseBoundary.TimesOfDayAsText, 1)], 1, 0)).ShouldBeFalse();

    [Theory]
    [InlineData(1, false)]
    [InlineData(0, true)]
    public void should_need_every_silo_at_the_boundary(int minorsBefore, bool expected) =>
        Reached(new([(Release(minorsBefore), 1), (Release(0), 1)], 0, 0)).ShouldEqual(expected);

    static SemanticVersion Release(int minorsBefore) =>
        new(ClusterReleaseBoundary.TimesOfDayAsText.Major, ClusterReleaseBoundary.TimesOfDayAsText.Minor - minorsBefore, 0);

    static bool Reached(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        return TimesOfDayAsTextFloor.IsReached(releases);
    }
}
