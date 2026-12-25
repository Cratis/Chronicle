// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

public class and_the_superseded_job_delivers_to_many_partitions : given.a_superseded_catch_up_that_is_still_live
{
    static readonly Key[] _partitions = [.. Enumerable.Range(0, 20).Select(_ => (Key)$"waiting-partition-{_}")];
    int _stepReads;

    async Task Establish()
    {
        await HoldForTheSameCatchUp(_partitions);
        HasUnfinishedSteps([.. _partitions.Append(_waitingPartition).Select(_ => new HandleEventsForPartitionState { Partition = _ })]);
    }

    async Task Because()
    {
        await SupersedeTheCatchUp(JobStatus.Running);
        await Settle();
        _stepReads = StepReads;
    }

    [Fact] void should_not_start_a_catch_up_for_any_of_them() => PartitionsCaughtUpFromTheWaitingEvent.ShouldBeEmpty();
    [Fact] void should_read_the_steps_once() => _stepReads.ShouldEqual(1);
}
