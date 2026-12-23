// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_ProjectionFutureReferenceFloor;

public class when_checking_the_floor : Specification
{
    /// <summary>Derived from the boundary, so that raising it for a later release keeps this below it.</summary>
    static readonly SemanticVersion _older = new(ClusterReleaseBoundary.ProjectionFutureReferences.Major - 1, 0, 0);
    bool _unknown;
    bool _below;
    bool _at;
    bool _mixed;
    bool _unpublished;

    static IClusterReleases Releases(ClusterReleaseSummary summary)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(summary);
        return releases;
    }

    void Because()
    {
        _unknown = ProjectionFutureReferenceFloor.IsReached(null);
        _below = ProjectionFutureReferenceFloor.IsReached(Releases(new([(_older, 3)], 0, 0)));
        _at = ProjectionFutureReferenceFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureReferences, 3)], 0, 0)));
        _mixed = ProjectionFutureReferenceFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureReferences, 2), (_older, 1)], 0, 0)));
        _unpublished = ProjectionFutureReferenceFloor.IsReached(Releases(new([(ClusterReleaseBoundary.ProjectionFutureReferences, 2)], 1, 0)));
    }

    [Fact] void should_not_be_reached_without_known_releases() => _unknown.ShouldBeFalse();
    [Fact] void should_not_be_reached_below_the_boundary() => _below.ShouldBeFalse();
    [Fact] void should_be_reached_at_the_boundary() => _at.ShouldBeTrue();
    [Fact] void should_not_be_reached_in_a_mixed_cluster() => _mixed.ShouldBeFalse();
    [Fact] void should_not_be_reached_while_a_silo_is_unpublished() => _unpublished.ShouldBeFalse();
}
