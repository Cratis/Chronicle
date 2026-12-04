// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

public class when_adding_a_future_at_a_held_sequence_number_with_another_event_type : given.the_futures_grain
{
    ProjectionFuture _held;
    ProjectionFuturesStamp _before;
    ProjectionFuturesSnapshot _after;
    int _pending;

    async Task Because()
    {
        _held = CreateFuture(1, new EventType("First", EventTypeGeneration.First));
        await _grain.AddFuture(_held);
        _before = (await _grain.GetFuturesIfChanged(null)).Stamp;
        _pending = await _grain.AddFuture(CreateFuture(1, new EventType("Second", EventTypeGeneration.First)));
        _after = await _grain.GetFuturesIfChanged(_before);
    }

    [Fact] void should_report_the_held_future_only() => _pending.ShouldEqual(1);
    [Fact] void should_leave_the_stamp_unchanged() => _after.Futures.ShouldBeNull();
}
