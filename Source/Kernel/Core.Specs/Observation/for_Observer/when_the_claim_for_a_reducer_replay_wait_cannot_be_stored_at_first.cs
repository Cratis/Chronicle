// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_the_claim_for_a_reducer_replay_wait_cannot_be_stored_at_first : given.a_reducer_with_a_missing_replay_job
{
    readonly given.faultable_observer_state_storage _faultable = new();

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState) =>
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    [Fact]
    public async Task should_leave_the_hold_and_store_the_claim_with_its_wait_on_the_next_tick()
    {
        var originalEpoch = Claim.Epoch;
        await _observer.TransitionTo<Routing>();
        await _faultable.WriteStateAsync();
        _faultable.FailNextWrite(new IOException("The observer state could not be stored"));
        await _silo.TimerRegistry.FireAllAsync();

        IsHeld.ShouldBeTrue();
        Failed.ShouldBeEmpty();
        var persisted = _faultable.Persisted!.PartitionClaims!.Single();
        persisted.Epoch.ShouldEqual(originalEpoch);
        persisted.WaitsUntil.ShouldBeNull();

        await AdvanceAndCheck(TimeSpan.FromMinutes(1));

        IsHeld.ShouldBeTrue();
        Failed.ShouldBeEmpty();
        persisted = _faultable.Persisted!.PartitionClaims!.Single();
        persisted.Epoch.ShouldNotEqual(originalEpoch);
        persisted.WaitsUntil.ShouldEqual(_clock.GetUtcNow() + _wait);
        (await LateJobMayRun()).ShouldBeFalse();

        await AdvanceAndCheck(_wait);
        IsHeld.ShouldBeFalse();
        Failed.Single().ReplayEpoch.ShouldNotBeNull();
    }
}
