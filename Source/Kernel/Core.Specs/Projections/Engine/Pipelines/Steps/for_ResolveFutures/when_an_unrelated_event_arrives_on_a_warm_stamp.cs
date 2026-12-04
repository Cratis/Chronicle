// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_an_unrelated_event_arrives_on_a_warm_stamp : given.a_resolve_futures_step_over_a_real_grain
{
    async Task Establish()
    {
        _onChildNext = _ => throw new InvalidOperationException("Child cannot resolve yet");
        for (ulong sequence = 1; sequence <= 3; sequence++) await _grain.AddFuture(FutureAt(sequence));
    }

    async Task Because()
    {
        await _step.Perform(_projection, _context);
        await _step.Perform(_projection, _context);
    }

    [Fact] void should_transfer_the_futures_only_once() => EntriesReturned.ShouldEqual([3d, 0d, 0d, 0d]);
    [Fact] void should_keep_the_futures_pending() => _tracker.Futures.Count.ShouldEqual(3);
    [Fact] void should_keep_the_tracker_pending() => _tracker.HasPending.ShouldBeTrue();
}
