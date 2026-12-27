// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.TestKit;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_a_terminal_catch_up_did_not_report : an_observer_with_its_jobs
{
    static readonly Key _livePartition = "live";
    readonly JobId _jobId = JobId.New();
    readonly faultable_observer_state_storage _stored = new();
    JobStateWithLastHandledEvent _job;
    ObserverState? _crashPoint;

    public when_a_terminal_catch_up_did_not_report() => _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _stored : null!;

    protected override ObserverState PersistedObserverState => _crashPoint ?? _stored.Persisted ?? base.PersistedObserverState;

    protected override Configuration.Observers CreateObserversConfig() => new() { WriteCoalescingInterval = 0, StatePersistenceBatchInterval = 1 };

    async Task Establish()
    {
        _events.Append(10, partition.Value.ToString()!);
        _events.Append(11, other_partition.Value.ToString()!);
        ObserverHasMovedTo(10);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_jobId));
        await _observer.CatchUp();
        var request = StartedRequests<CatchUpObserverRequest>().Single();
        await _observer.RegisterCatchingUpPartitions(_jobId, request.OwnershipEpoch, [partition, other_partition]);
        await RunPartitionStep(new(request.ObserverKey, request.ObserverType, other_partition, 10UL, 11UL, EventObservationState.None, request.EventTypes));
        await _observer.Handle(_livePartition, [_events.Append(12, _livePartition.Value.ToString()!)]);
        _stored.Persisted!.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(13));
        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL, 12UL });
        _jobsManager.ClearReceivedCalls();

        _job = new()
        {
            Id = _jobId,
            Status = JobStatus.CompletedWithFailures,
            Request = request,
            LastHandledEventSequenceNumber = 11UL,
            IncompletePartitions = [new(partition, EventSequenceNumber.Unavailable, 10UL)]
        };
        _jobStorage.GetJob(_jobId).Returns(Catch<JobState, JobStorageError>.Success(_job));
        _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(_job));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_deliver_only_the_missed_event_when_the_watchdog_checks_or_the_observer_reactivates(bool reactivate)
    {
        if (reactivate)
        {
            await Crash();
            await Subscribe();
        }
        else
        {
            await _observer.RunWatchdogAsync();
        }
        await RunStartedCatchUps();

        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL, 12UL, 10UL });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_not_settle_again_when_the_real_callback_arrives_after_recovery(bool reactivate)
    {
        await _observer.RunWatchdogAsync();
        var request = StartedRequests<CatchUpObserverPartitionRequest>().Single();
        await RunStartedCatchUps();
        await _observer.PartitionCaughtUp(partition, 10UL, 10UL, request.OwnershipEpoch);
        _jobsManager.ClearReceivedCalls();
        if (reactivate)
        {
            _crashPoint = _stored.Persisted;
            await Crash();
            await Subscribe();
        }

        await _observer.CaughtUp(_jobId, 11UL, EventSequenceNumber.Unavailable);
        await RunStartedCatchUps();

        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL, 12UL, 10UL });
    }

    [Fact]
    public async Task should_leave_a_running_job_to_its_callback_when_the_callback_races_the_recovery_read()
    {
        var read = new TaskCompletionSource<Catch<JobStateWithLastHandledEvent, JobStorageError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(
            _ => read.Task,
            _ => Task.FromResult(Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(_job)));
        var watchdog = _observer.RunWatchdogAsync();
        var callback = _observer.CaughtUp(_jobId, 11UL, EventSequenceNumber.Unavailable);
        var running = new JobStateWithLastHandledEvent { Id = _jobId, Request = _job.Request, Status = JobStatus.Running };
        read.SetResult(Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(running));
        await Task.WhenAll(watchdog, callback);
        await RunStartedCatchUps();

        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL, 12UL, 10UL });
    }

    [Fact]
    public async Task should_hold_back_live_delivery_until_a_failed_read_is_retried()
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(
            _ => Task.FromException<Catch<JobStateWithLastHandledEvent, JobStorageError>>(new InvalidOperationException()),
            _ => Task.FromResult(Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(_job)));
        var claim = _stored.Persisted!.ObserverWideClaim;
        await _observer.RunWatchdogAsync();
        await _observer.Handle(_livePartition, [_events.Append(13, _livePartition.Value.ToString()!)]);

        _stored.Persisted!.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(13));
        _stored.Persisted!.ObserverWideClaim.ShouldEqual(claim);
        _stored.Persisted!.CatchingUpPartitions.ShouldContain(partition);
        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL, 12UL });

        await _observer.RunWatchdogAsync();
        StartedRequests<CatchUpObserverPartitionRequest>().Any(request => request.Key == partition && request.FromSequenceNumber == 10UL).ShouldBeTrue();
        await RunStartedCatchUps();
        _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(10));
        _receivedByHealthyClient.ShouldContain(new EventSequenceNumber(13));
    }

    [Fact]
    public async Task should_not_rewind_when_the_completed_job_was_cleared()
    {
        _jobStorage.GetJob(_jobId).Returns(Catch<JobState, JobStorageError>.FromError(JobStorageError.NotFound));
        _jobStorage.Read<JobStateWithLastHandledEvent>(_jobId).Returns(Catch<JobStateWithLastHandledEvent, JobStorageError>.FromError(JobStorageError.NotFound));

        await Crash();
        await Subscribe();

        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(13));
        StartedRequests<CatchUpObserverRequest>().ShouldBeEmpty();
        StartedRequests<CatchUpObserverPartitionRequest>().ShouldBeEmpty();
    }

    [Fact]
    public async Task should_leave_a_durable_partition_owner_if_the_silo_stops_at_the_wide_release()
    {
        ObserverState? atRelease = null;
        _stored.Writing = state =>
        {
            if (state.ObserverWideClaim is null) atRelease ??= state with { CatchingUpPartitions = state.CatchingUpPartitions.ToHashSet() };
        };
        await _observer.RunWatchdogAsync();
        var request = StartedRequests<CatchUpObserverPartitionRequest>().Single();
        var released = atRelease ?? throw new InvalidOperationException("The observer did not persist the wide claim release.");
        var owner = released.PartitionClaims!.Single(claim => claim.Partition == partition);
        owner.Holder.ShouldEqual(ClaimHolderKind.PartitionCatchUp);
        owner.Epoch.Value.ShouldEqual(request.OwnershipEpoch!.Value);
        released.CatchingUpPartitions.ShouldContain(partition);
        released.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(13));

        _crashPoint = released;
        HasOutstandingJobs(new JobState { Id = JobId.New(), Request = request, Status = JobStatus.Running, Created = DateTimeOffset.UtcNow });
        await Crash();
        await Subscribe();
        await RunStartedCatchUps();
        await _observer.PartitionCaughtUp(partition, 10UL, 10UL, request.OwnershipEpoch);

        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL, 12UL, 10UL });
        _stateStorage.State.CatchingUpPartitions.ShouldNotContain(partition);
    }

    Task Subscribe() => _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, subscription.EventTypes, SiloAddress.Zero,
        new ConnectedClient { ConnectionId = "connection", Version = "1.0.0" });
}
