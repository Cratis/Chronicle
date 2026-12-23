// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Projections.for_ProjectionFutures.given;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_adding_a_reference_at_a_held_sequence_number_from_another_event_sequence : Specification
{
    readonly FuturesTelemetry _telemetry = new();
    ProjectionFutures _grain;

    async Task Establish()
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        (_grain, _) = await a_persisted_futures_store.CreateStore(_telemetry, FuturesTelemetry.Key, releases: releases);
    }

    void Destroy() => _telemetry.Dispose();

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_store_one_reference_for_each_event_sequence(bool pinned)
    {
        var previous = Reference("the-previous-sequence");
        var current = Reference("the-current-sequence");

        await Add(previous, pinned);
        await Add(current, pinned);
        await Add(Reference("the-current-sequence"), pinned);

        (await _grain.GetFutures()).Select(future => future.Id).ShouldContainOnly(previous.Id, current.Id);
    }

    static Concepts.Projections.ProjectionFuture Reference(string eventSequenceId) =>
        a_persisted_futures_store.Future(1, 0) with { IsReference = true, EventSequenceId = new EventSequenceId(eventSequenceId) };

    Task<int> Add(Concepts.Projections.ProjectionFuture future, bool pinned) =>
        pinned ? _grain.AddPinnedFuture(future) : _grain.AddFuture(future);
}
