// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_processing_many_unrelated_events : given.a_resolve_futures_step_over_a_real_grain
{
    const int Pending = 1_000;
    const int Events = 100;

    async Task Establish()
    {
        _onChildNext = _ => throw new InvalidOperationException("Child cannot resolve yet");
        for (ulong sequence = 1; sequence <= Pending; sequence++) await _grain.AddFuture(FutureAt(sequence));
    }

    async Task Because()
    {
        for (var index = 0; index < Events; index++) await _step.Perform(_projection, _context);
    }

    [Fact] void should_transfer_the_pending_futures_exactly_once() => EntriesReturned.Sum().ShouldEqual(Pending);
    [Fact] void should_probe_the_grain_once_per_pass() => ListReads.ShouldEqual(Events * 2);
}
