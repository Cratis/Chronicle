// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_a_future_resolves_inside_the_event : given.a_resolve_futures_step_over_a_real_grain
{
    async Task Establish()
    {
        ResolveWithoutChanges();
        await _grain.AddFuture(FutureAt(1));
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_not_keep_a_stale_list() => _tracker.Futures.ShouldBeEmpty();
    [Fact] void should_not_keep_converted_events_for_the_resolved_future() => _tracker.Converted.ShouldBeEmpty();
    [Fact] void should_no_longer_be_pending() => _tracker.HasPending.ShouldBeFalse();
    [Fact] async Task should_have_resolved_it_in_the_grain() => (await _grain.GetFuturesWithReferences()).ShouldBeEmpty();
}
