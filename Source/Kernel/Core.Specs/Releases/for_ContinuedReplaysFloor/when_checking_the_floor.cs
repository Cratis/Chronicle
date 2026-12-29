// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases.for_ContinuedReplaysFloor;

public class when_checking_the_floor : Specification
{
    static readonly SemanticVersion _unidentified = new(1, 0, 0);

    static bool IsReached(params SemanticVersion[] cluster)
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([.. cluster.Select(_ => (_, 1))], 0, 0));
        return ContinuedReplaysFloor.IsReached(releases);
    }

    [Fact] void should_not_be_reached_without_known_releases() => ContinuedReplaysFloor.IsReached(null).ShouldBeFalse();
    [Fact] void should_be_reached_at_the_boundary() => IsReached(ClusterReleaseBoundary.ContinuedReplays).ShouldBeTrue();
    [Fact] void should_not_be_reached_while_one_silo_is_below_the_boundary() => IsReached(ClusterReleaseBoundary.ContinuedReplays, ClusterReleaseBoundary.WholeReplayEnd).ShouldBeFalse();
    [Fact] void should_not_be_reached_while_one_of_the_silos_is_a_development_build() => IsReached(ClusterReleaseBoundary.ContinuedReplays, _unidentified).ShouldBeFalse();
}
