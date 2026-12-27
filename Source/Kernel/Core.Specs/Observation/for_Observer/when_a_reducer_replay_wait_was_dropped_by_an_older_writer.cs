// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_a_reducer_replay_wait_was_dropped_by_an_older_writer : given.a_reducer_with_a_missing_replay_job
{
    [Fact]
    public async Task should_start_one_new_wait_without_rereading_the_end_during_that_activation()
    {
        await RouteAndRepair();
        var firstEpoch = Claim.Epoch;
        var elapsed = TimeSpan.FromMinutes(2);
        _clock.Advance(elapsed);
        ChangeStoredEnd(null);
        await RestartAndRoute();
        var nextEpoch = Claim.Epoch;
        nextEpoch.ShouldNotEqual(firstEpoch);
        Claim.WaitsUntil.ShouldEqual(_clock.GetUtcNow() + _wait);

        ChangeStoredEnd(null);
        await AdvanceAndCheck(_wait - elapsed);
        IsHeld.ShouldBeTrue();
        Failed.ShouldBeEmpty();
        Claim.Epoch.ShouldEqual(nextEpoch);
        await AdvanceAndCheck(elapsed);

        IsHeld.ShouldBeFalse();
        Failed.Single().ReplayEpoch.ShouldNotBeNull();
    }
}
