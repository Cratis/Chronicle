// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_a_subject_is_erased_after_its_future_was_parked : given.a_parking_futures_grain
{
    const string UnavailablePerson = "fictional-unavailable-person";
    const string OtherUnavailablePerson = "fictional-other-unavailable-person";

    Exception? _countFailure;

    public enum Departure
    {
        Resolved = 0,
        Readmitted = 1,
        RemovedByAnotherActivation = 2,
        ReplacedByAnotherActivation = 3
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(100)]
    public async Task should_remove_the_content_of_every_one_after_activation(int batchSize)
    {
        await Park(Future(1), Future(2), Future(3));
        Erase(Person);
        await Activate(enabled: false, batchSize: batchSize);

        await CheckUntilDone();

        var parked = await Parked();
        parked.Select(future => future.Reason).ShouldEqual([ParkReason.SubjectErased, ParkReason.SubjectErased, ParkReason.SubjectErased]);
        parked.ShouldEachConformTo(future => ((IDictionary<string, object?>)future.Future.Event.Content).Count == 0);
        Logged().Contains(Person).ShouldBeFalse();
    }

    [Fact]
    public async Task should_keep_the_content_of_a_subject_that_is_not_erased()
    {
        var future = Future(1);
        await Park(future);
        await Activate();

        await Check(1);
        _clock.Advance(_reprobeInterval);
        await Check(1);

        (await Parked()).Single().Future.ShouldEqual(future);
        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_remove_content_erased_after_the_first_pass(bool parkedAtActivation)
    {
        var future = Future(1);
        if (parkedAtActivation)
        {
            await Park(future);
            await Activate();
        }
        else
        {
            await _persisted.Save(_projectionId, future);
            var grain = await Activate();
            _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
            (await grain.ReportNotApplicable(future.Id, ParkReason.ChildPathNotFound, _currentSequence)).ShouldBeTrue();
        }

        await Check(1);
        (await StrippedSequenceNumbers()).ShouldBeEmpty();
        NextCheckIsDueIn().ShouldEqual(_reprobeInterval);

        Erase(Person);
        _clock.Advance(_reprobeInterval);
        await Check(1);

        (await StrippedSequenceNumbers()).ShouldEqual([1UL]);
        ((IDictionary<string, object?>)(await Parked()).Single().Future.Event.Content).ShouldBeEmpty();
        _clock.Advance(_reprobeInterval);
        await Check(1);
        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    }

    [Fact]
    public async Task should_keep_the_content_and_the_check_running_while_the_lookups_fail()
    {
        await Park(Future(1), Future(2), Future(3), Future(4));
        FailErasureLookups(new InvalidOperationException());
        var grain = await Activate();

        await Check(20);

        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(1);
        NextCheckIsDueIn().ShouldEqual(_reprobeInterval);
        (await grain.GetParkedCount()).ShouldEqual(4);
        (await Parked()).ShouldEachConformTo(parked => parked.Reason == ParkReason.RetryFailedAfterAge);
    }

    [Fact]
    public async Task should_not_check_references()
    {
        await Park(Reference(1));
        Erase(Person);
        await Activate();

        await CheckUntilDone();

        (await Parked()).Single().Reason.ShouldEqual(ParkReason.RetryFailedAfterAge);
    }

    [Theory]
    [InlineData(Departure.Resolved)]
    [InlineData(Departure.Readmitted)]
    [InlineData(Departure.RemovedByAnotherActivation)]
    [InlineData(Departure.ReplacedByAnotherActivation)]
    public async Task should_not_pass_over_a_future_when_an_earlier_one_leaves_during_the_check(Departure departure)
    {
        var futures = new[] { Reference(1), Future(2), Future(3), Future(4) }.Select(WithIdInOrder).ToArray();
        await Park(futures);
        Erase(Person);
        var grain = await Activate(batchSize: 2);
        await _silo.TimerRegistry.FireAllAsync();
        (await StrippedSequenceNumbers()).ShouldEqual([2UL]);

        switch (departure)
        {
            case Departure.Resolved:
                await grain.ResolveFuture(futures[0].Id);
                break;
            case Departure.Readmitted:
                (await grain.Readmit([futures[0].Id], _currentSequence)).ShouldEqual(new ReadmitResult(1, 0, 3));
                break;
            case Departure.ReplacedByAnotherActivation:
                await _persisted.Remove(_projectionId, futures[0].Id);
                await Park(WithIdInOrder(Reference(5), 4));
                break;
            default:
                await _persisted.Remove(_projectionId, futures[0].Id);
                break;
        }

        await CheckUntilDone();

        (await StrippedSequenceNumbers()).ShouldEqual([2UL, 3UL, 4UL]);
    }

    [Fact]
    public async Task should_not_pass_over_any_when_one_is_removed_and_the_removal_is_not_confirmed()
    {
        var futures = new[] { Reference(1), Future(2), Future(3), Future(4) }.Select(WithIdInOrder).ToArray();
        await Park(futures);
        Erase(Person);
        var grain = await Activate(batchSize: 2, persisted: FailingToReadParked(0));
        await _silo.TimerRegistry.FireAllAsync();

        _countFailure = new InvalidOperationException();
        await Catch.Exception(() => grain.ResolveFuture(futures[0].Id));
        _countFailure = null;
        await CheckUntilDone();

        (await StrippedSequenceNumbers()).ShouldEqual([2UL, 3UL, 4UL]);
    }

    [Fact]
    public async Task should_continue_with_the_next_future_when_a_lookup_fails()
    {
        var unavailable = WithContext(Future(1), context => context with { Subject = UnavailablePerson });
        await Park(new[] { unavailable, Future(2) }.Select(WithIdInOrder).ToArray());
        Erase(Person);
        FailErasureLookups(UnavailablePerson, new InvalidOperationException());
        await Activate();

        await Check(1);

        (await StrippedSequenceNumbers()).ShouldEqual([2UL]);
        NextCheckIsDueIn().ShouldEqual(_reprobeInterval);
    }

    [Fact]
    public async Task should_check_a_future_again_until_its_subject_has_an_answer()
    {
        await ParkForUnavailableSubjects(UnavailablePerson);
        await Activate();
        await Check(10);
        (await StrippedSequenceNumbers()).ShouldBeEmpty();
        NextCheckIsDueIn().ShouldEqual(_reprobeInterval);

        Erase(UnavailablePerson);
        await CheckUntilDone();

        (await StrippedSequenceNumbers()).ShouldEqual([1UL]);
    }

    [Fact]
    public async Task should_not_let_a_future_without_an_answer_hold_up_later_passes()
    {
        await ParkForUnavailableSubjects(UnavailablePerson, OtherUnavailablePerson);
        await Activate(batchSize: 1);
        await Check(10);

        Erase(OtherUnavailablePerson);
        await Check(3);

        (await StrippedSequenceNumbers()).ShouldEqual([2UL]);
        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(1);
    }

    [Fact]
    public async Task should_stop_when_the_remaining_future_has_left()
    {
        var futures = await ParkForUnavailableSubjects(UnavailablePerson);
        await Activate();
        await Check(10);

        await _persisted.Remove(_projectionId, futures[0].Id);

        await CheckUntilDone();
    }

    [Theory]
    [InlineData(2, 0)]
    [InlineData(6, 1)]
    public async Task should_retry_a_failed_read_of_the_parked_futures_until_it_succeeds(int failures, int expectedWarnings)
    {
        await Park(Future(1));
        Erase(Person);
        await Activate(persisted: FailingToReadParked(failures));

        for (var attempt = 0; attempt < failures; attempt++)
        {
            await Check(1);
            NextCheckIsDueIn().ShouldEqual(_reprobeInterval);
        }

        await CheckUntilDone();

        (await StrippedSequenceNumbers()).ShouldEqual([1UL]);
        _logger.Entries.Count(entry => entry.Message.Contains("Could not read the parked futures")).ShouldEqual(expectedWarnings);
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(10, true)]
    public async Task should_check_again_quickly_when_a_later_pass_does_not_finish(int batchSize, bool stopAtTimeLimit)
    {
        await Park(new[] { Future(1), Future(2) }.Select(WithIdInOrder).ToArray());
        await Activate(batchSize: batchSize);
        await Check(batchSize == 1 ? 3 : 1);
        NextCheckIsDueIn().ShouldEqual(_reprobeInterval);

        if (stopAtTimeLimit)
        {
            _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
                .Returns(_ =>
                {
                    _clock.Advance(TimeSpan.FromSeconds(5));
                    return Task.FromResult<EncryptionKeyErasure?>(null);
                });
        }

        _clock.Advance(_reprobeInterval);
        await Check(1);

        NextCheckIsDueIn().ShouldEqual(TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task should_continue_in_the_next_turn_after_five_seconds()
    {
        await Park(new[] { Future(1), Future(2), Future(3) }.Select(WithIdInOrder).ToArray());
        _keys.GetErasureForRelease(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EncryptionKeyIdentifier>())
            .Returns(_ =>
            {
                _clock.Advance(TimeSpan.FromSeconds(3));
                return Task.FromResult<EncryptionKeyErasure?>(new(1u, ["fingerprint"], false));
            });
        await Activate();

        await _silo.TimerRegistry.FireAllAsync();
        (await StrippedSequenceNumbers()).ShouldEqual([1UL, 2UL]);

        await _silo.TimerRegistry.FireAllAsync();
        (await StrippedSequenceNumbers()).ShouldEqual([1UL, 2UL, 3UL]);
    }

    TimeSpan NextCheckIsDueIn()
    {
        var registrations = _silo.TimerRegistry.Mock.Invocations;
        return ((GrainTimerCreationOptions)registrations[registrations.Count - 1].Arguments[3]).DueTime;
    }

    async Task<IEnumerable<ulong>> StrippedSequenceNumbers() =>
        (await Parked()).Where(parked => parked.Reason == ParkReason.SubjectErased).Select(parked => parked.Future.Event.Context.SequenceNumber.Value).Order();

    async Task<ProjectionFuture[]> ParkForUnavailableSubjects(params string[] subjects)
    {
        var futures = subjects
            .Select((subject, index) => WithIdInOrder(WithContext(Future((ulong)index + 1), context => context with { Subject = subject }), index))
            .ToArray();
        await Park(futures);
        foreach (var subject in subjects)
        {
            FailErasureLookups(subject, new InvalidOperationException());
        }

        return futures;
    }

    IProjectionFuturesStorage FailingToReadParked(int failures)
    {
        var persisted = Substitute.For<IProjectionFuturesStorage>();
        persisted.GetForProjection(_projectionId).Returns(_ => _persisted.GetForProjection(_projectionId));
        persisted.CountParked(_projectionId).Returns(_ => _countFailure is null ? _persisted.CountParked(_projectionId) : Task.FromException<int>(_countFailure));
        persisted.Remove(_projectionId, Arg.Any<ProjectionFutureId>()).Returns(call => _persisted.Remove(_projectionId, call.ArgAt<ProjectionFutureId>(1)));
        persisted.GetStoredSubject(_projectionId, Arg.Any<ProjectionFutureId>())
            .Returns(call => _persisted.GetStoredSubject(_projectionId, call.ArgAt<ProjectionFutureId>(1)));
        persisted.StripAndPark(_projectionId, Arg.Any<ProjectionFutureId>(), Arg.Any<ParkReason>(), Arg.Any<DateTimeOffset>())
            .Returns(call => _persisted.StripAndPark(_projectionId, call.ArgAt<ProjectionFutureId>(1), call.ArgAt<ParkReason>(2), call.ArgAt<DateTimeOffset>(3)));
        persisted.GetParkedAfter(_projectionId, Arg.Any<ProjectionFutureId?>(), Arg.Any<int>())
            .Returns(call => failures-- > 0
                ? Task.FromException<IEnumerable<ParkedFutureScanEntry>>(new InvalidOperationException())
                : _persisted.GetParkedAfter(_projectionId, call.ArgAt<ProjectionFutureId?>(1), call.ArgAt<int>(2)));
        return persisted;
    }

    async Task Check(int times)
    {
        for (var time = 0; time < times; time++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    async Task CheckUntilDone()
    {
        for (var tick = 0; tick < 20 && _silo.TimerRegistry.NumberOfActiveTimers > 0; tick++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }

        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    }
}
