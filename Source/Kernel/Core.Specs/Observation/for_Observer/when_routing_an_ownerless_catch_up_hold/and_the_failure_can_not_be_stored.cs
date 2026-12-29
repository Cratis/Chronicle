// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_the_failure_can_not_be_stored : given.an_observer_with_a_stored_catch_up_hold
{
    readonly given.failing_storage<FailedPartitions> _failures = new();
    bool _heldAfterFirstFailure;
    bool _heldAfterSecondFailure;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState) =>
        silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    async Task Establish()
    {
        await RestoreStoredHold(null);
        _failures.FailWrites = true;
    }

    async Task Because()
    {
        await RouteAndSettle();
        _heldAfterFirstFailure = _stateStorage.State.CatchingUpPartitions.Contains(_partition);
        await RouteAndSettle();
        _heldAfterSecondFailure = _stateStorage.State.CatchingUpPartitions.Contains(_partition);
        _failures.FailWrites = false;
        await RouteAndSettle();
    }

    [Fact] void should_keep_the_hold_when_the_write_fails() => _heldAfterFirstFailure.ShouldBeTrue();
    [Fact] void should_still_keep_the_hold_when_the_write_fails_again() => _heldAfterSecondFailure.ShouldBeTrue();
    [Fact] void should_store_the_failure_once_it_can() => _failures.Writes.ShouldEqual(1);
    [Fact] void should_record_one_attempt() => _failures.State.Partitions.Single().Attempts.Count().ShouldEqual(1);
    [Fact] void should_release_the_hold_in_the_end() => _stateStorage.State.CatchingUpPartitions.ShouldNotContain(_partition);
}
