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

    [Theory]
    [InlineData(true, Source, "child", 0)]
    [InlineData(true, "another-source", "child", 1)]
    [InlineData(true, Source, "another-type", 1)]
    [InlineData(false, Source, "child", 0)]
    [InlineData(false, "another-source", "child", 1)]
    [InlineData(false, Source, "another-type", 1)]
    public async Task should_compare_the_event_source_and_type_when_a_sequence_is_not_known(bool isParkedReference, string source, string eventType, int expected)
    {
        await Park(isParkedReference ? Reference(1) : Future(1));
        var grain = await Activate();
        var delivered = WithContext(isParkedReference ? Future(1) : Reference(1), context => context with { EventSourceId = source, EventType = new EventType(eventType, 1) });

        var pending = isParkedReference
            ? await grain.AddFuture(delivered)
            : await grain.AddFutureReference(delivered, pinned: false);

        pending.ShouldEqual(expected);
        (await Pending()).Count(future => future.Id == delivered.Id).ShouldEqual(expected);
        (await Parked()).Length.ShouldEqual(1);
    }

    [Fact]
    public async Task should_remove_a_pending_future_from_a_previous_sequence_without_storing_it_again()
    {
        await Park(Reference(1));
        var grain = await Activate();
        await grain.AddFuture(WithContext(Future(1), context => context with { EventSourceId = "another-source" }));

        var pending = await grain.AddFutureReference(Reference(1), pinned: false);

        pending.ShouldEqual(0);
        (await Pending()).ShouldBeEmpty();
        (await Parked()).Length.ShouldEqual(1);
    }

    [Fact]
    public async Task should_store_it_when_the_parked_one_is_stripped()
    {
        var stripped = Future(1);
        await Park(stripped);
        await _persisted.StripAndPark(_projectionId, stripped.Id, ParkReason.SubjectErased, given.FuturesTelemetry.Now);
        var grain = await Activate();
        var delivered = Future(1);

        (await grain.AddFuture(delivered)).ShouldEqual(1);

        (await Pending()).Single().Id.ShouldEqual(delivered.Id);
        (await Parked()).Single().Future.Id.ShouldEqual(stripped.Id);
    }

    static Task<int> AddWithContent(ProjectionFutures grain, ProjectionFuture future, bool pinned) =>
        pinned ? grain.AddPinnedFuture(future) : grain.AddFuture(future);
}
