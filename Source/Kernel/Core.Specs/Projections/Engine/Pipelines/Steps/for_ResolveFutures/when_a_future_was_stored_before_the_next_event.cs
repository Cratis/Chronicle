// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_future_was_stored_before_the_next_event : given.a_resolve_futures_step_over_a_real_grain
{
    ProjectionFuture _first;
    ProjectionFuture _stored;

    async Task Establish()
    {
        _onChildNext = _ => throw new InvalidOperationException("Child cannot resolve yet");
        _first = FutureAt(1);
        _stored = FutureAt(2);
        await _grain.AddFuture(_first);
    }

    async Task Because()
    {
        await _step.Perform(_projection, _context);
        await _grain.AddFuture(_stored);
        await _step.Perform(_projection, _context);
    }

    [Fact] void should_see_the_stored_future() => _tracker.Futures.Select(future => future.Id).ShouldContainOnly(_first.Id, _stored.Id);
}
