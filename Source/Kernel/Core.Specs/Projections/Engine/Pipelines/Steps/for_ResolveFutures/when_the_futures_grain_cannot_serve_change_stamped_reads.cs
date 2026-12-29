// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_futures_grain_cannot_serve_change_stamped_reads : given.a_resolve_futures_step
{
    ProjectionFuture _future;

    void Establish()
    {
        _future = CreateFuture();
        _projectionFutures.GetFuturesWithReferences().Returns(Task.FromResult<IEnumerable<ProjectionFuture>>([_future]));
        _projectionFutures.GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>())
            .Returns(Task.FromException<ProjectionFuturesSnapshot>(new NotSupportedException("Method not found on the older activation")));
    }

    async Task Because()
    {
        await _step.Perform(_projection, _context);
        await _step.Perform(_projection, _context);
    }

    [Fact] void should_read_the_full_list() => _tracker.Futures.ShouldContainOnly(_future);
    [Fact] void should_keep_the_future_pending() => _tracker.HasPending.ShouldBeTrue();
    [Fact] void should_stop_attempting_the_change_stamped_read() => _projectionFutures.Received(1).GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>());
}
