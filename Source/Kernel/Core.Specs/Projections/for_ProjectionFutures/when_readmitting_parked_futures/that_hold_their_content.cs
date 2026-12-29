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
    public async Task should_keep_a_future_parked_when_the_redacted_event_is_of_another_type()
    {
        var future = Future(1);
        await Park(future);
        Redact(future, originalEventType: "another");
        var grain = await Activate();

        (await Readmit(grain, future, byId: true)).ShouldEqual(new ReadmitResult(0, 1, 1));

        (await Parked()).Single().Future.ShouldEqual(future);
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

    [Fact]
    public async Task should_stop_reading_after_a_failed_read_and_go_past_that_future_in_the_next_call()
    {
        var futures = new[] { Future(1), Future(2), Future(3), Reference(4) }.Select(WithIdInOrder).ToArray();
        await Park(futures);
        Append(futures[1]);
        Append(futures[2]);
        _unreadable = 1;
        _readFailure = new InvalidOperationException();
        var grain = await Activate();

        (await grain.ReadmitNext(10, ReadmitSource.Automatic, _currentSequence)).ShouldEqual(new ReadmitResult(1, 1, 3));
        SequenceNumbersRead.ShouldEqual([1UL]);

        (await grain.ReadmitNext(1, ReadmitSource.Automatic, _currentSequence)).ShouldEqual(new ReadmitResult(1, 0, 2));
        SequenceNumbersRead.ShouldEqual([1UL, 2UL]);
        (await Pending()).Select(future => future.Id).ShouldContainOnly(futures[1].Id, futures[3].Id);
    }

    [Fact]
    public async Task should_read_only_one_requested_future_when_the_reads_fail()
    {
        var futures = new[] { Future(1), Future(2), Future(3), Reference(4) };
        await Park(futures);
        _readFailure = new InvalidOperationException();
        var grain = await Activate();

        (await grain.Readmit(futures.Select(future => future.Id).ToArray(), _currentSequence)).ShouldEqual(new ReadmitResult(1, 3, 3));

        SequenceNumbersRead.Count().ShouldEqual(1);
        (await Pending()).Single().Id.ShouldEqual(futures[3].Id);
    }

    [Theory]
    [InlineData(true, 1)]
    [InlineData(false, 0)]
    public async Task should_stop_reading_after_five_seconds(bool byId, int skipped)
    {
        var futures = new[] { Future(1), Future(2), Future(3) };
        await Park(futures);
        foreach (var future in futures)
        {
            Append(future);
        }

        _onRead = () => _clock.Advance(TimeSpan.FromSeconds(3));
        var grain = await Activate();

        var result = byId
            ? await grain.Readmit(futures.Select(future => future.Id).ToArray(), _currentSequence)
            : await grain.ReadmitNext(10, ReadmitSource.Operator, _currentSequence);

        result.ShouldEqual(new ReadmitResult(2, skipped, 1));
        SequenceNumbersRead.Count().ShouldEqual(2);
    }

    static Task<ReadmitResult> Readmit(ProjectionFutures grain, ProjectionFuture future, bool byId) => byId
        ? grain.Readmit([future.Id], _currentSequence)
        : grain.ReadmitNext(10, ReadmitSource.Operator, _currentSequence);
}
