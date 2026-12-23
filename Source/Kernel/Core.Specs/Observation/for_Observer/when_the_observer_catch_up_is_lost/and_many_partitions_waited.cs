// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_many_partitions_waited : given.a_partition_waiting_for_the_observer_catch_up
{
    const int MaximumPasses = 200;
    static readonly Key[] _partitions = [.. Enumerable.Range(0, 200).Select(_ => (Key)$"waiting-partition-{_}")];
    int _startedInTheFirstPass;

    async Task Establish()
    {
        await HoldForTheSameCatchUp(_partitions);
        await DeliverLaterEventOfAnotherPartition();
    }

    async Task Because()
    {
        await LoseTheCatchUpAndRestart();
        _startedInTheFirstPass = PartitionsCaughtUpFromTheWaitingEvent.Intersect(_partitions).Count();
        for (var pass = 0; pass < MaximumPasses && PartitionsCaughtUpFromTheWaitingEvent.Intersect(_partitions).Count() < _partitions.Length; pass++)
        {
            await _silo.TimerRegistry.FireAllAsync();
        }
    }

    [Fact] void should_start_some_in_the_first_pass() => _startedInTheFirstPass.ShouldBeGreaterThan(0);
    [Fact] void should_not_start_all_in_the_first_pass() => _startedInTheFirstPass.ShouldBeLessThan(_partitions.Length);
    [Fact] void should_catch_up_every_partition_once() => PartitionsCaughtUpFromTheWaitingEvent.Count(_partitions.Contains).ShouldEqual(_partitions.Length);
    [Fact] void should_catch_up_every_partition() => PartitionsCaughtUpFromTheWaitingEvent.Intersect(_partitions).Count().ShouldEqual(_partitions.Length);
}
