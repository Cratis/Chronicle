// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_delayed_handler_publishes_an_older_empty_list : given.a_resolve_futures_step_over_a_real_grain
{
    ProjectionFuture _future;

    async Task Establish()
    {
        ResolveWithAChild();
        _future = FutureAt(1);
        await _grain.AddFuture(_future);
        _projectionFutures.GetFuturesWithReferencesIfChanged(Arg.Any<ProjectionFuturesStamp?>()).Returns(async call =>
        {
            var snapshot = await _grain.GetFuturesWithReferencesIfChanged(call.Arg<ProjectionFuturesStamp?>());

            // A handler that read the store before the future was added publishes its older, empty list while this pass is reading.
            _tracker.Update(new ProjectionFuturesStamp(Guid.NewGuid(), 0), []);
            return snapshot;
        });
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_resolve_the_future_the_pass_read() => _context.PendingFutureSaves.Select(save => save.FutureId).ShouldContainOnly(_future.Id);
    [Fact] void should_keep_pending() => _tracker.HasPending.ShouldBeTrue();
}
