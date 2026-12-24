// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures;

[PerFactSpecificationLifecycle]
public class when_a_subject_is_erased_after_its_future_was_parked : given.a_parking_futures_grain
{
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

        await CheckUntilDone();

        (await Parked()).Single().Future.ShouldEqual(future);
    }

    [Fact]
    public async Task should_keep_the_content_and_activate_when_the_lookups_fail()
    {
        await Park(Future(1), Future(2), Future(3), Future(4));
        FailErasureLookups(new InvalidOperationException());
        var grain = await Activate();

        await CheckUntilDone();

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

    async Task CheckUntilDone()
    {
        for (var tick = 0; tick < 5 && _silo.TimerRegistry.NumberOfActiveTimers > 0; tick++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }

        _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
    }
}
