// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_StoreFutures;

public class when_the_grain_refuses_a_reference : given.a_store_futures_step
{
    readonly List<ProjectionFuture> _offered = [];
    ProjectionFuture _first;
    ProjectionFuture _second;

    void Establish()
    {
        var releases = Substitute.For<IClusterReleases>();
        releases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.ProjectionFutureReferences, 1)], 0, 0));
        _step = new StoreFutures(_tracker, new ProjectionFuturesStore(_projectionFutures), _logger) { ClusterReleases = releases };
        _event = _event with { Content = new { childId = "child" }.AsExpandoObject() };
        _first = FutureAt(1);
        _second = FutureAt(2);
        _context.AddDeferredFuture(_first);
        _context.AddDeferredFuture(_second);
        _projectionFutures.AddFuture(Arg.Any<ProjectionFuture>()).Returns(call =>
        {
            var future = call.Arg<ProjectionFuture>();
            _offered.Add(future);
            return future.IsReference
                ? Task.FromException<int>(new ProjectionFutureReferencesNotSupportedByCluster())
                : Task.FromResult(1);
        });
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_offer_a_reference_once() => _offered.Count(future => future.IsReference).ShouldEqual(1);
    [Fact] void should_store_every_future_in_the_form_of_a_mixed_cluster() => _offered.Where(future => !future.IsReference).ShouldEqual([_first, _second]);
    [Fact] void should_have_pending_futures() => _tracker.HasPending.ShouldBeTrue();

    ProjectionFuture FutureAt(EventSequenceNumber sequenceNumber) => CreateFuture() with
    {
        Event = _event with { Context = _event.Context with { SequenceNumber = sequenceNumber } }
    };
}
