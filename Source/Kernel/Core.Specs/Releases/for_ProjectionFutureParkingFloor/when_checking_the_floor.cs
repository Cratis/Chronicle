// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_ProjectionFutureParkingFloor;

public class when_checking_the_floor : Specification
{
    static readonly SemanticVersion _older = ClusterReleaseBoundary.ProjectionFutureReferences;
    static readonly SemanticVersion _later = new(ClusterReleaseBoundary.ProjectionFutureParking.Major + 1, 0, 0);
    bool _unknown;
    bool _below;
    bool _at;
    bool _mixed;
    bool _laterUpgrade;
    bool _omitted;
    bool _unpublished;

    static IClusterReleases Releases(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        return releases;
    }

    void Because()
    {
        _unknown = ProjectionFutureParkingFloor.IsReached(null);
        _below = ProjectionFutureParkingFloor.IsReached(Releases(new([(_older, 3)], 0, 0)));
        _at = ProjectionFutureParkingFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureParking, 3)], 0, 0)));
        _mixed = ProjectionFutureParkingFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureParking, 2), (_older, 1)], 0, 0)));
        _laterUpgrade = ProjectionFutureParkingFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureParking, 2), (_later, 1)], 0, 0)));
        _omitted = ProjectionFutureParkingFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureParking, 2)], 0, 1)));
        _unpublished = ProjectionFutureParkingFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureParking, 2)], 1, 0)));
    }

    [Fact] void should_not_be_reached_without_known_releases() => _unknown.ShouldBeFalse();
    [Fact] void should_not_be_reached_below_the_boundary() => _below.ShouldBeFalse();
    [Fact] void should_be_reached_at_the_boundary() => _at.ShouldBeTrue();
    [Fact] void should_not_be_reached_while_one_silo_is_below_the_boundary() => _mixed.ShouldBeFalse();
    [Fact] void should_stay_reached_while_a_later_release_is_rolled_out() => _laterUpgrade.ShouldBeTrue();
    [Fact] void should_not_be_reached_when_releases_are_omitted() => _omitted.ShouldBeFalse();
    [Fact] void should_not_be_reached_while_a_silo_is_unpublished() => _unpublished.ShouldBeFalse();
    [Fact] void should_only_be_reached_where_references_are_supported() => ProjectionFutureReferenceFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureParking, 3)], 0, 0))).ShouldBeTrue();
}
