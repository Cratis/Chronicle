// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_failing_partition;

public class and_the_partition_recovers_after_the_failure_write_throws : given.an_observer_with_subscription_for_specific_event_type
{
    const string Partition = "Something";

    readonly given.failing_storage<FailedPartitions> _failures = new();
    Exception _error;
    bool _inFlightAfterWriteFailed;

    protected override void ConfigureProbes(TestKitSilo silo) =>
        silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    async Task Establish()
    {
        _failures.FailWrites = true;
        _error = await Catch.Exception(() => _observer.PartitionFailed(Partition, 42UL, ["Failed"], string.Empty));
        _inFlightAfterWriteFailed = _stateStorage.State.InFlightPartitions.Contains(Partition);
        _failures.FailWrites = false;
    }

    async Task Because() => await _observer.FailedPartitionRecovered(Partition, 42UL);

    [Fact] void should_propagate_the_write_failure() => _error.ShouldBeSame(_failures.Error);
    [Fact] void should_keep_the_marker_when_the_write_fails() => _inFlightAfterWriteFailed.ShouldBeTrue();
    [Fact] void should_clear_the_marker_on_recovery() => _stateStorage.State.InFlightPartitions.ShouldNotContain((Key)Partition);
}
