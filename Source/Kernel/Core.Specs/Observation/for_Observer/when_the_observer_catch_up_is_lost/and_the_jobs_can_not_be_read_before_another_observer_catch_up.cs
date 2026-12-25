// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_the_observer_catch_up_is_lost;

/// <summary>
/// Routing could not tell that the catch-up was lost, and started another one from the shared cursor, past the waiting event.
/// </summary>
public class and_the_jobs_can_not_be_read_before_another_observer_catch_up : given.a_partition_waiting_for_the_observer_catch_up
{
    bool _heldAfterTheConclusion;

    Task Establish() => DeliverLaterEventOfAnotherPartition();

    async Task Because()
    {
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Failed(new IOException("The job storage is unavailable")));
        await LoseTheCatchUpAndRoute();
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty));
        await ConcludeAnotherCatchUp();
        _heldAfterTheConclusion = _stateStorage.State.CatchingUpPartitions.Contains(_waitingPartition);
        await _silo.TimerRegistry.FireAllAsync();
    }

    [Fact] void should_leave_the_partition_out_of_the_other_catch_up() => _leftOutOfAnotherCatchUp.ShouldContain(_waitingPartition);
    [Fact] void should_apply_the_conclusion() => _stateStorage.State.LastHandledEventSequenceNumber.Value.ShouldEqual(150UL);
    [Fact] void should_keep_the_hold_when_the_other_catch_up_concludes() => _heldAfterTheConclusion.ShouldBeTrue();
    [Fact] void should_catch_up_from_the_waiting_event() => PartitionsCaughtUpFromTheWaitingEvent.ShouldContain(_waitingPartition);
}
