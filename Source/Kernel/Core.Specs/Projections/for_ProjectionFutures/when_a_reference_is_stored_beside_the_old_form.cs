// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_a_reference_is_stored_beside_the_old_form : Specification
{
    readonly IClusterReleases _releases = Substitute.For<IClusterReleases>();
    readonly FuturesTelemetry _telemetry = new();
    readonly ProjectionFuture _old = a_persisted_futures_store.Future(1, 0);
    readonly ProjectionFuture _reference = a_persisted_futures_store.Future(2, 0) with { IsReference = true };
    ProjectionFutures _grain;
    IEnumerable<ProjectionFuture> _toOlderCaller;
    ProjectionFuturesSnapshot _snapshotToOlderCaller;
    IEnumerable<ProjectionFuture> _toCaller;
    ProjectionFuturesSnapshot _snapshotToCaller;
    Exception _addedByOlderCaller;
    Exception _addedPinnedByOlderCaller;

    async Task Establish()
    {
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        (_grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: _releases);
        await _grain.AddFuture(_old);
        await _grain.AddFutureReference(_reference, pinned: false);

        // An older silo is back in the cluster.
        _releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 1, 0));
    }

    async Task Because()
    {
        _toOlderCaller = await _grain.GetFutures();
        _snapshotToOlderCaller = await _grain.GetFuturesIfChanged(null);
        _toCaller = (await _grain.GetFuturesWithReferences()).ToArray();
        _snapshotToCaller = await _grain.GetFuturesWithReferencesIfChanged(null);
        var another = a_persisted_futures_store.Future(3, 0) with { IsReference = true };
        _addedByOlderCaller = await Catch.Exception(() => _grain.AddFuture(another));
        _addedPinnedByOlderCaller = await Catch.Exception(() => _grain.AddPinnedFuture(another));
    }

    void Destroy() => _telemetry.Dispose();

    [Fact] void should_only_return_the_old_form_to_an_older_caller() => _toOlderCaller.ShouldContainOnly(_old);
    [Fact] void should_only_return_the_old_form_to_an_older_caller_that_asks_for_changes() => _snapshotToOlderCaller.Futures!.ShouldContainOnly(_old);
    [Fact] void should_return_both_forms_to_a_caller_that_knows_references() => _toCaller.ShouldContainOnly(_old, _reference);
    [Fact] void should_return_both_forms_to_a_caller_that_knows_references_and_asks_for_changes() => _snapshotToCaller.Futures!.ShouldContainOnly(_old, _reference);
    [Fact] void should_refuse_a_reference_from_an_older_caller() => _addedByOlderCaller.ShouldBeOfExactType<ProjectionFutureReferencesNotSupportedByCluster>();
    [Fact] void should_refuse_a_pinned_reference_from_an_older_caller() => _addedPinnedByOlderCaller.ShouldBeOfExactType<ProjectionFutureReferencesNotSupportedByCluster>();
}
