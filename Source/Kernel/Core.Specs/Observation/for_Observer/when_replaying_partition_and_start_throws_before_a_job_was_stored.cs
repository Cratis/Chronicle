// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_replaying_partition_and_start_throws_before_a_job_was_stored : given.an_observer_replaying_a_partition_from_a_held_back_event
{
    readonly TimeoutException _startException = new();
    readonly List<CatchUpObserverPartitionRequest> _catchUps = [];
    Exception _observedException;
    bool _jobStorageCanBeRead;
    bool _heldAfterStart;
    bool _heldAfterFailedWatchdogCheck;
    int _catchUpsWhileUnreadable;

    void Establish()
    {
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(_jobStorageCanBeRead
            ? Catch<IImmutableList<JobState>>.Success(ImmutableList<JobState>.Empty)
            : Catch<IImmutableList<JobState>>.Failed(new InvalidOperationException())));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Any<ReplayObserverPartitionRequest>())
            .Returns(Task.FromException<Result<JobId, StartJobError>>(_startException));
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(call =>
            {
                _catchUps.Add(call.Arg<CatchUpObserverPartitionRequest>());
                return Task.FromResult(Result<JobId, StartJobError>.Success(JobId.New()));
            });
    }

    async Task Because()
    {
        _observedException = await Cratis.Specifications.Catch.Exception(() => _observer.ReplayPartition(_partition));
        _heldAfterStart = _stateStorage.State.ReplayingPartitions.Contains(_partition);
        await _observer.CheckHealth();
        _heldAfterFailedWatchdogCheck = _stateStorage.State.ReplayingPartitions.Contains(_partition);
        _catchUpsWhileUnreadable = _catchUps.Count;

        // Other partitions may have advanced the observer-wide cursor before the next watchdog check.
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 99UL, NextEventSequenceNumber = 100UL };
        _jobStorageCanBeRead = true;
        await _observer.CheckHealth();
    }

    [Fact] void should_report_the_original_start_exception() => ReferenceEquals(_observedException, _startException).ShouldBeTrue();
    [Fact] void should_keep_the_hold_after_the_start_fails() => _heldAfterStart.ShouldBeTrue();
    [Fact] void should_keep_the_hold_when_the_watchdog_cannot_read_the_job_store() => _heldAfterFailedWatchdogCheck.ShouldBeTrue();
    [Fact] void should_not_start_catch_up_until_the_job_store_can_be_read() => _catchUpsWhileUnreadable.ShouldEqual(0);
    [Fact] void should_release_the_hold_when_the_watchdog_confirms_the_job_does_not_exist() => _stateStorage.State.ReplayingPartitions.ShouldNotContain(_partition);
    [Fact] void should_catch_up_the_partition_from_the_original_held_back_event() =>
        _catchUps.Select(_ => (_.Key, _.FromSequenceNumber)).ShouldContainOnly((_partition, _heldBack));
}
