// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_the_release_floor_exposes_references : Specification
{
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();
    readonly FuturesTelemetry _telemetry = new();
    ProjectionFutures _grain;
    ProjectionFuturesSnapshot _below;
    ProjectionFuturesSnapshot _mixed;
    bool[] _deliveredForms;
    ProjectionFuturesSnapshot _after;

    async Task Establish()
    {
        ReachFloor();
        (_grain, _) = await given.a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: _releases);
        await _grain.AddFuture(given.a_persisted_futures_store.Future(1, 0));
        await _grain.AddFuture(given.a_persisted_futures_store.Future(2, 0) with { IsReference = true });
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 1, 0));
    }

    async Task Because()
    {
        _below = await _grain.GetFuturesIfChanged(null);
        ReachFloor();
        _mixed = await _grain.GetFuturesIfChanged(_below.Stamp);
        _deliveredForms = [.. _mixed.Futures!.Select(future => future.IsReference)];
        await _grain.ResolveFuture(_mixed.Futures!.Single(future => !future.IsReference).Id);
        _after = await _grain.GetFuturesIfChanged(_mixed.Stamp);
    }

    void Destroy() => _telemetry.Dispose();

    [Fact] void should_still_read_the_old_form_below_the_floor() => _below.Futures!.Single().ParentKey.Value.ShouldEqual("parent");
    [Fact] void should_deliver_both_forms_at_the_floor() => _deliveredForms.ShouldEqual([false, true]);
    [Fact] void should_remove_only_the_resolved_old_form() => _after.Futures!.Single().IsReference.ShouldBeTrue();

    void ReachFloor() => _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
}
