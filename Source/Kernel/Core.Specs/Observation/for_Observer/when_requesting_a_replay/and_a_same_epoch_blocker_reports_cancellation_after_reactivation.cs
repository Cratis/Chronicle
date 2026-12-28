// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Orleans.TestKit;

namespace Cratis.Chronicle.Observation.for_Observer.when_requesting_a_replay;

public sealed class and_a_same_epoch_blocker_reports_cancellation_after_reactivation : given.an_unsubscribed_projection
{
    static readonly TimeSpan _watchdogTimeout = TimeSpan.FromSeconds(5);
    readonly for_Observer.given.snapshotting_observer_state_storage _snapshots = new();
    readonly JobId _blocker = JobId.New();
    readonly TaskCompletionSource _removal = new(TaskCreationOptions.RunContinuationsAsynchronously);
    ObserverWideClaim _waitingClaim;

    public and_a_same_epoch_blocker_reports_cancellation_after_reactivation() => ConfigureStorage(_silo, ObserverState.Empty);

    protected override ObserverState PersistedObserverState => _snapshots.PersistedState;

    protected override void ConfigureStorage(TestKitSilo silo, ObserverState persistedState)
    {
        _snapshots.PersistedState = persistedState;
        silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _snapshots : null!;
    }

    async Task Establish()
    {
        (await _observer.RequestReplay()).ShouldEqual(ReplayRequestOutcome.Pending);
        _waitingClaim = PersistedObserverState.ObserverWideClaim!;
        _waitingClaim.Job.ShouldEqual(JobId.NotSet);
        HasOutstandingJobs(new JobState
        {
            Id = _blocker,
            Status = JobStatus.Removing,
            Request = new ReplayObserverRequest(_observerKey, ObserverType.Projection, [EventType.Unknown]) { OwnershipEpoch = _waitingClaim.Epoch.Value }
        });
        _jobsManager.Delete(Arg.Any<JobId>()).Returns(_removal.Task);
        await Subscribe();
        await _observer.RunWatchdogAsync().WaitAsync(_watchdogTimeout, TimeProvider.System);
        _jobsManager.ReceivedCalls().Count(call =>
            call.GetMethodInfo().Name == nameof(IJobsManager.Delete) && call.GetArguments().OfType<JobId>().Contains(_blocker)).ShouldEqual(1);

        // The delete is still waiting for the job's report when the observer loses its in-memory blocker set.
        await Crash();
        var reactivated = await _observer.GetState();
        reactivated.IsReplaying.ShouldBeTrue();
        reactivated.ObserverWideClaim.ShouldEqual(_waitingClaim);
    }

    Task Because() => _observer.ReplayCancelled(_waitingClaim.Epoch.Value, _blocker);

    void Destroy() => _removal.TrySetResult();

    [Fact] void should_keep_the_requested_replay_pending() => PersistedObserverState.IsReplaying.ShouldBeTrue();
    [Fact] void should_keep_the_waiting_claim() => PersistedObserverState.ObserverWideClaim.ShouldEqual(_waitingClaim);
}
