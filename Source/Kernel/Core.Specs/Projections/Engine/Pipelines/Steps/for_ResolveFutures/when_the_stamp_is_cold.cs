// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_stamp_is_cold : given.a_resolve_futures_step_over_a_real_grain
{
    async Task Establish()
    {
        _onChildNext = _ => throw new InvalidOperationException("Child cannot resolve yet");
        for (ulong sequence = 1; sequence <= 3; sequence++) await _grain.AddFuture(FutureAt(sequence));
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_remember_the_stamp() => _tracker.Stamp.ShouldNotBeNull();
    [Fact] void should_transfer_the_full_list_once() => EntriesReturned.Take(1).ShouldEqual([3d]);
    [Fact] void should_not_transfer_it_again_for_the_probe() => EntriesReturned.Skip(1).ShouldEqual([0d]);
}
