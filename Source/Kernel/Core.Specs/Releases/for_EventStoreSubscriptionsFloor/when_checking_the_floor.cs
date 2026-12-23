// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_EventStoreSubscriptionsFloor;

public class when_checking_the_floor : Specification
{
    [Fact]
    void should_keep_history_when_the_host_has_no_release_service() => EventStoreSubscriptionsFloor.IsReached(null).ShouldBeTrue();

    [Theory]
    [InlineData(19, 262, false)]
    [InlineData(19, 263, true)]
    [InlineData(1, 0, true)]
    public void should_decide_for_a_single_release(int major, int minor, bool expected) =>
        Reached(new([(new SemanticVersion(major, minor, 0), 2)], 0, 0)).ShouldEqual(expected);

    [Theory]
    [InlineData(262, false)]
    [InlineData(263, true)]
    public void should_allow_mixed_releases_only_when_every_silo_reaches_the_floor(int oldestMinor, bool expected) =>
        Reached(new([(new SemanticVersion(19, oldestMinor, 0), 1), (new SemanticVersion(19, 264, 0), 1)], 0, 0)).ShouldEqual(expected);

    [Theory]
    [InlineData(1, 0)] // Includes an unparsable manifest version, counted as unpublished.
    [InlineData(0, 1)]
    public void should_hold_back_when_the_release_summary_is_incomplete(int unpublished, int omitted) =>
        Reached(new([(ClusterReleaseBoundary.CommittedSubscriptions, 1)], unpublished, omitted)).ShouldBeFalse();

    [Fact]
    void should_hold_back_when_no_silos_are_listed() => Reached(new([], 0, 0)).ShouldBeFalse();

    static bool Reached(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        return EventStoreSubscriptionsFloor.IsReached(releases);
    }
}
