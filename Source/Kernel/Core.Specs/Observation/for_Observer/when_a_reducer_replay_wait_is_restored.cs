// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_a_reducer_replay_wait_is_restored : given.a_reducer_with_a_missing_replay_job
{
    [Theory]
    [InlineData(2, 5, 3)]
    [InlineData(2, 60, 5)]
    [InlineData(6, 5, 0)]
    public async Task should_wait_only_the_time_left_within_the_limit(int minutesBeforeRestart, int storedEndInMinutes, int minutesLeft)
    {
        await RouteAndRepair();
        var epoch = Claim.Epoch;
        ChangeStoredEnd(_clock.GetUtcNow() + TimeSpan.FromMinutes(storedEndInMinutes));
        _clock.Advance(TimeSpan.FromMinutes(minutesBeforeRestart));
        await RestartAndRoute();
        if (minutesLeft != 0)
        {
            await AdvanceAndCheck(TimeSpan.FromMinutes(minutesLeft) - TimeSpan.FromSeconds(1));
            IsHeld.ShouldBeTrue();
            Claim.Epoch.ShouldEqual(epoch);
            Failed.ShouldBeEmpty();
            await AdvanceAndCheck(TimeSpan.FromSeconds(1));
        }
        else
        {
            await AdvanceAndCheck(TimeSpan.Zero);
        }

        IsHeld.ShouldBeFalse();
        Failed.Single().ReplayEpoch.ShouldNotBeNull();
    }
}
