// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_routing_an_ownerless_catch_up_hold;

public class and_a_failed_quarantine_write_is_followed_by_a_reload : given.an_observer_with_a_stored_catch_up_hold
{
    readonly given.failing_storage<FailedPartitions> _failures = new();
    readonly given.snapshotting_observer_state_storage _observerStorage = new();
    readonly JobId _wideJob = JobId.New();
    readonly JobId _partitionJob = JobId.New();
    ObserverState _interruptedState;
    ObserverState _reloadedState;
    bool _reachedFailedWrite;

    protected override ObserverState PersistedObserverState => _observerStorage.RecordExists
        ? _observerStorage.PersistedState
        : base.PersistedObserverState;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState)
    {
        _observerStorage.PersistedState = persistedState;
        silo.Options.StorageFactory = type =>
        {
            if (type == typeof(ObserverState)) return _observerStorage;
            return type == typeof(FailedPartitions) ? _failures : null!;
        };
    }

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            ObserverWideClaim = new(ClaimHolderKind.ObserverCatchUp, _wideJob, new(HeldEpoch), _seededPosition, [])
        };
        HasOutstandingJobs(new JobState
        {
            Id = _wideJob,
            Status = JobStatus.Running,
            Type = typeof(CatchUpObserver),
            Request = new CatchUpObserverRequest(_observerKey, ObserverType.Reactor, _seededPosition, [event_type])
            {
                OwnershipEpoch = HeldEpoch
            }
        });
        await RestoreStoredHold(_grantPosition, claimedJob: _partitionJob);
        _failures.FailWrites = true;
    }

    async Task Because()
    {
        await RouteAndSettle();
        _interruptedState = _observerStorage.PersistedState;
        _reachedFailedWrite = _failures.State.IsFailed(_partition) && _failures.Writes == 0;

        // Nothing from the interrupted write reached the failure store. Discard that in-memory record too.
        _failures.State = new();
        _failures.FailWrites = false;
        await Crash();
        var reloaded = _stateStorage.State;
        _reloadedState = reloaded with { CatchingUpPartitions = reloaded.CatchingUpPartitions.ToHashSet() };
        _observer.SetSubscription(subscription);
        await RouteAndSettle();
    }

    [Fact] void should_reach_the_failure_write_without_committing_it() => _reachedFailedWrite.ShouldBeTrue();
    [Fact] void should_persist_the_partition_claim_through_the_interruption() => _interruptedState.PartitionClaims!.Single(_ => _.Partition == _partition).Job.ShouldEqual(_partitionJob);
    [Fact] void should_reload_with_the_wide_claim() => _reloadedState.ObserverWideClaim!.Job.ShouldEqual(_wideJob);
    [Fact] void should_reload_with_the_partition_claim() => _reloadedState.PartitionClaims!.Single(_ => _.Partition == _partition).Job.ShouldEqual(_partitionJob);
    [Fact] void should_reload_with_the_partition_still_held() => _reloadedState.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_store_the_quarantine_on_retry() => _failures.State.Partitions.Single().IsQuarantined.ShouldBeTrue();
    [Fact] void should_commit_the_failure_only_once() => _failures.Writes.ShouldEqual(1);
    [Fact] void should_release_the_hold_after_the_failure_is_stored() => PersistedObserverState.CatchingUpPartitions.ShouldNotContain(_partition);
}
