// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.when_readmitting_parked_futures;

[PerFactSpecificationLifecycle]
public class that_hold_their_content : given.a_parking_futures_grain
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_readmit_a_reference_once_the_event_is_found(bool byId)
    {
        var future = Future(1);
        await Park(future);
        Append(future);
        var grain = await Activate();

        (await Readmit(grain, future, byId)).ShouldEqual(new ReadmitResult(1, 0, 0));

        var pending = (await Pending()).Single();
        (pending.IsReference, pending.EventSequenceId).ShouldEqual((true, _currentSequence));
        pending.Event.Content.ShouldBeEmpty();
        (await grain.GetFutures()).ShouldBeEmpty();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_never_make_the_content_pending(bool isReadFailing)
    {
        var future = Future(1);
        await Park(future);
        _readFailure = isReadFailing ? new InvalidOperationException() : null;
        var grain = await Activate();

        (await Readmit(grain, future, byId: true)).ShouldEqual(new ReadmitResult(0, 1, 1));
        (await Readmit(grain, future, byId: false)).ShouldEqual(new ReadmitResult(0, 1, 1));

        (await Pending()).Length.ShouldEqual(0);
        (await Parked()).Single().Future.ShouldEqual(future);
    }

    [Fact]
    public async Task should_keep_the_content_when_the_erasure_lookup_fails()
    {
        var future = Future(1);
        await Park(future);
        FailErasureLookups(new InvalidOperationException());
        var grain = await Activate();

        (await Readmit(grain, future, byId: true)).ShouldEqual(new ReadmitResult(0, 1, 1));

        (await Parked()).Single().Future.ShouldEqual(future);
    }

    [Fact]
    public async Task should_strip_a_future_whose_subject_is_erased_and_never_readmit_it()
    {
        var future = Future(1);
        await Park(future);
        Erase(Person);
        var grain = await Activate();

        (await Readmit(grain, future, byId: true)).ShouldEqual(new ReadmitResult(0, 1, 1));
        Append(future);
        (await Readmit(grain, future, byId: true)).ShouldEqual(new ReadmitResult(0, 1, 1));

        var parked = (await Parked()).Single();
        parked.Reason.ShouldEqual(ParkReason.SubjectErased);
        parked.Future.Event.Content.ShouldBeEmpty();
        (await Pending()).Length.ShouldEqual(0);
    }

    [Fact]
    public async Task should_remove_a_future_whose_event_is_redacted()
    {
        var future = Future(1);
        await Park(future);
        Redact(future);
        var grain = await Activate();

        (await Readmit(grain, future, byId: true)).ShouldEqual(new ReadmitResult(0, 1, 0));

        (await Parked()).Length.ShouldEqual(0);
        (await Pending()).Length.ShouldEqual(0);
    }

    [Fact]
    public async Task should_reach_every_future_over_repeated_calls()
    {
        var futures = Enumerable.Range(1, 7).Select(number => Future((ulong)number)).OrderBy(future => future.Id.Value).ToArray();
        await Park(futures);
        Append(futures[6]);
        var grain = await Activate(batchSize: 2);

        var readmitted = 0;
        for (var call = 0; call < 4; call++)
        {
            readmitted += (await grain.ReadmitNext(2, ReadmitSource.Automatic, _currentSequence)).Readmitted;
        }

        readmitted.ShouldEqual(1);
        (await Pending()).Single().Id.ShouldEqual(futures[6].Id);
    }

    static Task<ReadmitResult> Readmit(ProjectionFutures grain, ProjectionFuture future, bool byId) => byId
        ? grain.Readmit([future.Id], _currentSequence)
        : grain.ReadmitNext(10, ReadmitSource.Operator, _currentSequence);
}
