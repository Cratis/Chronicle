// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_TimesOfDayAsTextFloor;

public class when_checking_the_floor : Specification
{
    [Fact] void should_be_reached_when_the_host_has_no_release_service() => TimesOfDayAsTextFloor.IsReached(null).ShouldBeTrue();
    [Fact] void should_hold_back_while_a_silo_has_not_published_its_release() => Reached(new([(ClusterReleaseBoundary.TimesOfDayAsText, 1)], 1, 0)).ShouldBeFalse();

    [Theory]
    [InlineData(278, false)]
    [InlineData(279, true)]
    public void should_need_every_silo_at_the_boundary(int oldestMinor, bool expected) =>
        Reached(new([(new SemanticVersion(19, oldestMinor, 0), 1), (new SemanticVersion(19, 279, 0), 1)], 0, 0)).ShouldEqual(expected);

    static bool Reached(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        return TimesOfDayAsTextFloor.IsReached(releases);
    }
}
