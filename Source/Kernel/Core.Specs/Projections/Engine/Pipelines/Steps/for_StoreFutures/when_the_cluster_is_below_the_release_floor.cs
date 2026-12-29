// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.System;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_StoreFutures;

public class when_the_cluster_is_below_the_release_floor : given.a_store_futures_step
{
    ProjectionFuture _deferred;
    ProjectionFuture _stored;

    void Establish()
    {
        var older = new SemanticVersion(ClusterReleaseBoundary.ProjectionFutureReferences.Major - 1, 0, 0);
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 2), (older, 1)], 0, 0));
        _step = new StoreFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _logger) { ClusterReleases = releases };
        _deferred = CreateFuture();
        _context.AddDeferredFuture(_deferred);
        _projectionFutures.AddFuture(Arg.Do<ProjectionFuture>(future => _stored = future)).Returns(1);
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_store_the_old_form() => _stored.ShouldEqual(_deferred);
}
