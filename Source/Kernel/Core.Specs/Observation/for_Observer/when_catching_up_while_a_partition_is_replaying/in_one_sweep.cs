// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Jobs.for_HandleEventsForObserver.given;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_catching_up_while_a_partition_is_replaying;

/// <summary>
/// A user replays one event source of a reactor taking pages. Events 10 and 11 are missed by live delivery, and the catch-up
/// in one sweep starts while that replay is not finished.
/// </summary>
public class in_one_sweep : given.an_observer_with_its_jobs
{
    static readonly EventSequenceNumber _missed = 10UL;
    static readonly EventSequenceNumber _missedOfOtherSource = 11UL;

    readonly List<AppendedEvent> _deliveredByCatchUp = [];
    ObserverSubscription _pageSubscription;
    CatchUpObserverRequest _catchUp;
    JobId _catchUpJob;
    bool _replayHeldDuringCatchUp;

    async Task Establish()
    {
        _definitionStorage.State = _definitionStorage.State with { Type = ObserverType.Reactor, EventTypes = [EventType.Unknown] };
        _pageSubscription = subscription with { SubscriberType = typeof(IPartitionPageObserverType) };
        _observer.SetSubscription(_pageSubscription);
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(_ => Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New())));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>()).Returns(call =>
        {
            _catchUp = call.Arg<CatchUpObserverRequest>();
            _catchUpJob = JobId.New();
            return Task.FromResult(Result<JobId, StartJobError>.Success(_catchUpJob));
        });
        _events.Append(8, partition.Value.ToString()!);
        ObserverHasMovedTo(_missed.Value);
        await _observer.ReplayPartition(partition);
        _events.Append(_missed.Value, partition.Value.ToString()!);
        _events.Append(_missedOfOtherSource.Value, other_partition.Value.ToString()!);
    }

    async Task Because()
    {
        await _observer.CatchUp();
        _replayHeldDuringCatchUp = (await _observer.GetState()).ReplayingPartitions.Contains(partition);

        var job = new given.a_one_sweep_catch_up_job_run();
        await job.InitializeAsync();
        job.RegisterWith(_observer, _catchUpJob);
        var arguments = await job.Prepare(_catchUp, _pageSubscription);

        var step = new given.a_page_sweep_step_run();
        await step.InitializeAsync();
        await step.Run(_observer, _pageSubscription, _events, arguments, _deliveredByCatchUp);
    }

    [Fact] void should_still_be_replaying_when_catching_up() => _replayHeldDuringCatchUp.ShouldBeTrue();
    [Fact] void should_deliver_the_other_event_source() => _deliveredByCatchUp.Select(_ => _.Context.SequenceNumber).ShouldContain(_missedOfOtherSource);
    [Fact] void should_not_have_failed_any_partition() => (IsFailed(partition) || IsFailed(other_partition)).ShouldBeFalse();
    [Fact] void should_not_deliver_the_replaying_event_source() => _deliveredByCatchUp.Select(_ => _.Context.SequenceNumber).ShouldNotContain(_missed);
}
