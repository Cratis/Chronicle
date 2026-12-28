// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_clearing_failed_partitions;

public class and_the_failure_write_threw : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "Something";

    readonly given.failing_storage<FailedPartitions> _failures = new();
    bool _inFlightBeforeClear;

    protected override void ConfigureProbes(TestKitSilo silo) =>
        silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    async Task Establish()
    {
        _failures.FailWrites = true;
        await Catch.Exception(() => _observer.PartitionFailed(Partition, 42UL, ["Failed"], string.Empty));
        _inFlightBeforeClear = _stateStorage.State.InFlightPartitions.Contains(Partition);
        _failures.FailWrites = false;
    }

    async Task Because() => await _observer.ClearFailedPartitions();

    [Fact] void should_have_held_the_partition_in_flight_before_clearing() => _inFlightBeforeClear.ShouldBeTrue();
    [Fact] void should_clear_the_in_flight_marker() => _stateStorage.State.InFlightPartitions.ShouldNotContain((Key)Partition);
}
