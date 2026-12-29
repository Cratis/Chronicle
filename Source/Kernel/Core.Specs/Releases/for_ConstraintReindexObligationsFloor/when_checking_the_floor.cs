// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_ConstraintReindexObligationsFloor;

public class when_checking_the_floor : Specification
{
    static readonly SemanticVersion _floor = ClusterReleaseBoundary.ConstraintReindexObligations;
    static readonly SemanticVersion _older = new(_floor.Major - 1, 0, 0);
    static readonly SemanticVersion _later = new(_floor.Major + 1, 0, 0);

    [Fact] void should_not_be_reached_without_known_releases() => ConstraintReindexObligationsFloor.IsReached(null).ShouldBeFalse();
    [Fact] void should_not_be_reached_below_the_boundary() => IsReached(new([(_older, 3)], 0, 0)).ShouldBeFalse();
    [Fact] void should_be_reached_at_the_boundary() => IsReached(new([(_floor, 3)], 0, 0)).ShouldBeTrue();
    [Fact] void should_be_reached_after_the_boundary() => IsReached(new([(_later, 3)], 0, 0)).ShouldBeTrue();
    [Fact] void should_not_be_reached_while_releases_are_mixed() => IsReached(new([(_floor, 2), (_older, 1)], 0, 0)).ShouldBeFalse();
    [Fact] void should_not_be_reached_when_releases_are_omitted() => IsReached(new([(_floor, 2)], 0, 1)).ShouldBeFalse();
    [Fact] void should_not_be_reached_while_a_silo_is_unpublished() => IsReached(new([(_floor, 2)], 1, 0)).ShouldBeFalse();

    static bool IsReached(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        return ConstraintReindexObligationsFloor.IsReached(releases);
    }
}
