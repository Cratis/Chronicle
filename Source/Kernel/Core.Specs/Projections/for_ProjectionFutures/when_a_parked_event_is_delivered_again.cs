// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_a_parked_event_is_delivered_again : given.a_parking_futures_grain
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(true, true)]
    public async Task should_not_store_it_again(bool isReference, bool pinned)
    {
        await Park(Reference(1));
        var grain = await Activate();
        await grain.AddFutureReference(Reference(2), pinned);

        var pending = isReference
            ? await grain.AddFutureReference(Reference(1), pinned)
            : await AddWithContent(grain, Future(1), pinned);

        pending.ShouldEqual(1);
        (await Pending()).Single().Event.Context.SequenceNumber.ShouldEqual((EventSequenceNumber)2);
        (await Parked()).Length.ShouldEqual(1);
    }

    [Theory]
    [InlineData(true, 2)]
    [InlineData(false, 0)]
    public async Task should_store_another_generation_only_when_pinned(bool pinned, int expected)
    {
        await Park(Reference(1));
        var grain = await Activate();

        foreach (var generation in new uint[] { 2, 3 })
        {
            await grain.AddFutureReference(
                WithContext(Reference(1), context => context with { EventType = new EventType("child", generation) }),
                pinned);
        }

        (await Pending()).Length.ShouldEqual(expected);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_store_an_event_from_another_sequence(bool pinned)
    {
        await Park(Reference(1, eventSequenceId: _otherSequence));
        var grain = await Activate();
        var future = Reference(1);

        await grain.AddFutureReference(future, pinned);

        (await Pending()).Select(pending => pending.Id).ShouldEqual([future.Id]);
    }

    static Task<int> AddWithContent(ProjectionFutures grain, ProjectionFuture future, bool pinned) =>
        pinned ? grain.AddPinnedFuture(future) : grain.AddFuture(future);
}
