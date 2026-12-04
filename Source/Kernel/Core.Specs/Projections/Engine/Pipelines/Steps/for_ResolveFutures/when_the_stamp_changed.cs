// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_stamp_changed : given.a_resolve_futures_step_over_a_real_grain
{
    ProjectionFuture _kept;

    async Task Establish()
    {
        _onChildNext = _ => throw new InvalidOperationException("Child cannot resolve yet");
        var resolved = FutureAt(1);
        _kept = FutureAt(2);
        await _grain.AddFuture(resolved);
        await _grain.AddFuture(_kept);
    }

    async Task Because()
    {
        await _step.Perform(_projection, _context);
        var first = _tracker.Futures.First(future => future.Id != _kept.Id);
        await _grain.ResolveFuture(first.Id);
        await _step.Perform(_projection, _context);
    }

    [Fact] void should_transfer_the_full_list_for_each_change() => EntriesReturned.ShouldEqual([2d, 0d, 1d, 0d]);
    [Fact] void should_hold_the_current_list() => _tracker.Futures.ShouldContainOnly(_kept);
}
