// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_adding_a_pinned_future_at_a_held_sequence_number_with_another_event_type : given.the_futures_grain
{
    ProjectionFuture _pinned;
    ProjectionFuturesStamp _before;
    ProjectionFuturesSnapshot _after;
    int _pending;

    async Task Because()
    {
        await _grain.AddFuture(CreateFuture(1, new EventType("First", EventTypeGeneration.First)));
        _before = (await _grain.GetFuturesIfChanged(null)).Stamp;
        _pinned = CreateFuture(1, new EventType("Second", EventTypeGeneration.First));
        _pending = await _grain.AddPinnedFuture(_pinned);
        _after = await _grain.GetFuturesIfChanged(_before);
    }

    [Fact] void should_add_the_future() => _pending.ShouldEqual(2);
    [Fact] void should_return_the_added_future() => _after.Futures!.ShouldContain(_pinned);
}
