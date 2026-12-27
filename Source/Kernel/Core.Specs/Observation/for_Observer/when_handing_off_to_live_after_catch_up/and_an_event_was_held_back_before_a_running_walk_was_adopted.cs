// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_handing_off_to_live_after_catch_up;

public class and_an_event_was_held_back_before_a_running_walk_was_adopted : given.a_paged_reactor_catching_up_behind_the_tail
{
    readonly TaskCompletionSource<IImmutableList<JobState>> _lookup = new(TaskCreationOptions.RunContinuationsAsynchronously);
    bool _preparing;
    bool _preparingAfterAdoption;
    ulong[] _deliveredWhilePreparing;

    async Task Establish()
    {
        await _observer.RegisterCatchingUpPartitions(_job, null, [], walkingEveryPartition: true);
        _jobsManager.GetJobs(Arg.Any<JobQuery>()).Returns(_ => _lookup.Task);
        _jobStepStorage.GetForJob(_job, Arg.Any<JobStepStatus[]>()).Returns(
            Catch<IImmutableList<JobStepState>>.Success(ImmutableList.Create<JobStepState>(new HandleEventsForObserverState())));
    }

    async Task Because()
    {
        var catchUp = _observer.CatchUp();
        _preparing = await _observer.IsPreparingCatchup();
        await Append(11);
        _deliveredWhilePreparing = [.. Delivered];

        // The observer adopts the walk again. The walk ends at 10, so only the handoff delivers the held back event.
        _lookup.SetResult(ImmutableList.Create(new JobState
        {
            Id = _job,
            Status = JobStatus.Running,
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, EventSequenceNumber.First, [])
        }));
        await catchUp;
        _preparingAfterAdoption = await _observer.IsPreparingCatchup();

        _log.Add(EventAt(12));
        await Conclude();
        await _silo.TimerRegistry.FireAllAsync();
        _jobsManager.ClearReceivedCalls();
        await Append(13);
    }

    [Fact] void should_be_preparing() => _preparing.ShouldBeTrue();
    [Fact] void should_adopt_the_running_walk() => _preparingAfterAdoption.ShouldBeFalse();
    [Fact] void should_hold_the_event_back() => _deliveredWhilePreparing.ShouldBeEmpty();
    [Fact] void should_deliver_every_event_once() => Delivered.ShouldEqual([11UL, 12UL, 13UL]);
    [Fact] void should_not_repair_the_delivered_event() => ShouldNotHaveStartedARepair();
}
