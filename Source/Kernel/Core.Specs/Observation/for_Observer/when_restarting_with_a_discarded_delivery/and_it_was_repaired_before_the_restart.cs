// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_with_a_discarded_delivery;

public class and_it_was_repaired_before_the_restart : given.an_observer_that_passed_the_discarded_delivery
{
    HeldBackPartition[] _storedAfterRepair;

    async Task Establish()
    {
        await Discard(5UL);
        await _observer.PartitionCaughtUp("Q", 9UL, 9UL, _catchUps.Single().OwnershipEpoch);
        HasOutstandingJobs();
        _storedAfterRepair = [.. _stored];
    }

    async Task Because() => await Restart();

    [Fact] void should_remove_the_event_once_it_was_read() => _storedAfterRepair.ShouldBeEmpty();
    [Fact] void should_not_repair_it_again() => _catchUps.ShouldBeEmpty();
}
