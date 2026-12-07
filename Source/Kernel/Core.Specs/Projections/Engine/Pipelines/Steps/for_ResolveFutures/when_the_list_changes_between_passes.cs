// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures;

public class when_the_list_changes_between_passes : given.a_resolve_futures_step_over_a_real_grain
{
    ProjectionFuture _first;
    ProjectionFuture _late;

    async Task Establish()
    {
        ResolveWithAChild();
        _first = FutureAt(1);
        _late = FutureAt(2);
        await _grain.AddFuture(_first);
        _beforeGrainCall = async call =>
        {
            if (call == 3) await _grain.AddFuture(_late);
        };
    }

    async Task Because() => await _step.Perform(_projection, _context);

    [Fact] void should_resolve_both_futures() => _context.PendingFutureSaves.Select(save => save.FutureId).ShouldContainOnly(_first.Id, _late.Id);
}
