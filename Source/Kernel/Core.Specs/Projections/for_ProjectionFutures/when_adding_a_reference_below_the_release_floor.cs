// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_adding_a_reference_below_the_release_floor : Specification
{
    readonly FuturesTelemetry _telemetry = new();
    ProjectionFutures _grain;
    Exception _exception;

    async Task Establish()
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 1, 0));
        (_grain, _) = await given.a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: releases);
    }

    async Task Because() => _exception = await Catch.Exception(() => _grain.AddFutureReference(given.a_persisted_futures_store.Future(1, 0) with { IsReference = true }, pinned: false));

    void Destroy() => _telemetry.Dispose();

    [Fact] void should_refuse_it() => _exception.ShouldBeOfExactType<ProjectionFutureReferencesNotSupportedByCluster>();
    [Fact] async Task should_not_store_it() => (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();
}
