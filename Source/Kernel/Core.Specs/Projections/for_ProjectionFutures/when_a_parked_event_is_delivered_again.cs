// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines.Steps;
using Cratis.Chronicle.Storage.Projections;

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
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_store_exactly_one_pending_future_on_replay(bool isReference)
    {
        await Park(Reference(1), Reference(1));
        var grain = await Activate();
        var replayed = ReplayedFuture();

        var pending = isReference
            ? await grain.AddFutureReference(ProjectionFutureReference.From(replayed, _currentSequence), pinned: false)
            : await grain.AddFuture(replayed);

        pending.ShouldEqual(1);
        (await Pending()).Single().Id.ShouldEqual(replayed.Id);
        (await Parked()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_keep_both_rows_if_removal_fails_and_remove_the_parked_one_on_retry_without_the_replay_flag(bool pinned)
    {
        var parked = Reference(1);
        await Park(parked);
        var persisted = Substitute.For<IProjectionFuturesStorage>();
        persisted.GetForProjection(_projectionId).Returns(_ => _persisted.GetForProjection(_projectionId));
        persisted.CountParked(_projectionId).Returns(_ => _persisted.CountParked(_projectionId));
        persisted.GetParkedIdsForEvent(_projectionId, 1).Returns(_ => _persisted.GetParkedIdsForEvent(_projectionId, 1));
        persisted.Save(_projectionId, Arg.Any<ProjectionFuture>())
            .Returns(call => _persisted.Save(_projectionId, call.Arg<ProjectionFuture>()));
        var failRemoval = true;
        persisted.Remove(_projectionId, parked.Id).Returns(_ => failRemoval
            ? Task.FromException(new InvalidOperationException())
            : _persisted.Remove(_projectionId, parked.Id));
        var grain = await Activate(persisted: persisted);
        var replayed = ReplayedFuture();

        (await Catch.Exception(() => AddWithContent(grain, replayed, pinned))).ShouldBeOfExactType<InvalidOperationException>();

        (await Pending()).Single().Id.ShouldEqual(replayed.Id);
        (await Parked()).Single().Future.Id.ShouldEqual(parked.Id);

        failRemoval = false;
        (await AddWithContent(grain, Future(1), pinned)).ShouldEqual(1);

        (await Pending()).Single().Id.ShouldEqual(replayed.Id);
        (await Parked()).ShouldBeEmpty();
    }

    [Fact]
    public async Task should_readmit_when_the_grain_still_holds_the_parked_future_as_pending()
    {
        var parked = Reference(1);
        var grain = await Activate();
        await grain.AddFutureReference(parked, pinned: false);
        await _persisted.Park(_projectionId, parked.Id, ParkReason.RetryFailedAfterAge, given.FuturesTelemetry.Now);
        var replayed = ReplayedFuture();

        (await grain.AddFuture(replayed)).ShouldEqual(1);

        (await grain.GetFuturesWithReferences()).Single().Id.ShouldEqual(replayed.Id);
        (await Pending()).Single().Id.ShouldEqual(replayed.Id);
        (await Parked()).ShouldBeEmpty();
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

    static ProjectionFuture ReplayedFuture() => WithContext(Future(1), context => context.WithState(EventObservationState.Replay));

    static Task<int> AddWithContent(ProjectionFutures grain, ProjectionFuture future, bool pinned) =>
        pinned ? grain.AddPinnedFuture(future) : grain.AddFuture(future);
}
