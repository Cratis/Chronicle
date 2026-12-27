// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Clients;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Orleans.TestKit;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer;

[PerFactSpecificationLifecycle]
public class when_incomplete_catch_up_concludes : given.an_observer_with_its_jobs
{
    readonly JobId _job = JobId.New();
    readonly failing_storage<FailedPartitions> _failures = new();
    CatchUpObserverRequest _request;

    public when_incomplete_catch_up_concludes() =>
        _silo.Options.StorageFactory = type => type == typeof(FailedPartitions) ? _failures : null!;

    async Task Establish()
    {
        _events.Append(10, partition.Value.ToString()!);
        _events.Append(11, partition.Value.ToString()!);
        _events.Append(12, other_partition.Value.ToString()!);
        ObserverHasMovedTo(10);
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(_job));
        await _observer.CatchUp();
        _request = StartedRequests<CatchUpObserverRequest>().Single();
        await _observer.RegisterCatchingUpPartitions(_job, _request.OwnershipEpoch, [partition, other_partition]);
        _jobsManager.ClearReceivedCalls();
    }

    [Fact]
    public async Task should_not_read_the_job_when_the_conclusion_reports_a_scanned_position()
    {
        await _observer.CaughtUp(_job, 12UL, 12UL);

        await _jobStorage.DidNotReceive().Read<JobStateWithLastHandledEvent>(_job);
    }

    [Fact]
    public async Task should_not_read_the_job_when_a_different_job_owns_the_walk()
    {
        var stale = JobId.New();
        await _observer.CaughtUp(stale, 12UL, EventSequenceNumber.Unavailable);

        await _jobStorage.DidNotReceive().Read<JobStateWithLastHandledEvent>(stale);
    }

    [Fact]
    public async Task should_not_settle_the_incomplete_partition_if_ownership_changes_during_the_read()
    {
        var read = new TaskCompletionSource<Catch<JobStateWithLastHandledEvent, JobStorageError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(read.Task);
        var concluding = _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        await _observer.GrantObserverWideBeforeStart(ClaimHolderKind.ObserverReplay, 10UL);
        read.SetResult(Incomplete(new IncompletePartition(partition, 10UL, 10UL)));
        await concluding;

        StartedRequests<CatchUpObserverPartitionRequest>().ShouldBeEmpty();
        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(10));
    }

    [Fact]
    public async Task should_deliver_the_unhandled_event_and_become_active_after_a_replay_failed_to_start()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromException<Result<JobId, StartJobError>>(new InvalidOperationException("Starting the replay job failed")));
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(new IncompletePartition(partition, 10UL, 10UL)));
        var error = await Cratis.Specifications.Catch.Exception(_observer.Replay);
        error.ShouldNotBeNull();

        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        _stateStorage.State.CatchingUpPartitions.ShouldNotContain(other_partition);
        await RunStartedCatchUps();
        await _silo.TimerRegistry.FireAllAsync();

        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL });
        IsFailed(other_partition).ShouldBeFalse();
        _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public async Task should_leave_everything_to_a_replay_whose_job_was_created_although_its_start_failed(bool everyStepCompleted, bool lookupFails)
    {
        await ReplayWhoseAnswerIsLost();
        if (lookupFails)
        {
            _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(Task.FromException<Catch<IImmutableList<JobState>>>(new InvalidOperationException("Jobs can not be looked up")));
        }

        await _observer.CaughtUp(_job, 12UL, everyStepCompleted ? 12UL : EventSequenceNumber.Unavailable);

        StartedRequests<CatchUpObserverPartitionRequest>().ShouldBeEmpty();
        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(10));
        _stateStorage.State.IsReplaying.ShouldBeTrue();
        _stateStorage.State.ObserverWideClaim!.Holder.ShouldEqual(ClaimHolderKind.ObserverReplay);
    }

    [Fact]
    public async Task should_start_the_replay_again_when_the_job_it_was_left_to_is_gone()
    {
        await ReplayWhoseAnswerIsLost();
        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        HasOutstandingJobs();
        _jobsManager.ClearReceivedCalls();
        AllowReplay();

        await _observer.RunWatchdogAsync();

        StartedRequests<ReplayObserverRequest>().Length.ShouldEqual(1);
        _stateStorage.State.IsReplaying.ShouldBeTrue();
    }

    [Fact]
    public async Task should_leave_the_incomplete_partition_to_a_replay_that_is_starting()
    {
        var start = new TaskCompletionSource<Result<JobId, StartJobError>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>()).Returns(start.Task);
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(new IncompletePartition(partition, 10UL, 10UL)));
        var replaying = _observer.Replay();

        var concluding = _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        start.SetResult(Result<JobId, StartJobError>.Success(JobId.New()));
        await replaying;
        await concluding;

        StartedRequests<CatchUpObserverPartitionRequest>().ShouldBeEmpty();
        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(10));
    }

    [Fact]
    public async Task should_leave_the_cursor_unchanged_and_allow_a_retry_after_a_read_error()
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(_ =>
            Task.FromException<Catch<JobStateWithLastHandledEvent, JobStorageError>>(new InvalidOperationException()), _ => Task.FromResult(Incomplete(new IncompletePartition(partition, 10UL, 10UL))));

        var error = await Cratis.Specifications.Catch.Exception(() => _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable));
        error.ShouldBeOfExactType<InvalidOperationException>();
        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(10));
        StartedRequests<CatchUpObserverPartitionRequest>().ShouldBeEmpty();

        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        StartedRequests<CatchUpObserverPartitionRequest>().Select(request => request.FromSequenceNumber).ShouldEqual(new EventSequenceNumber[] { 11UL });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_restart_from_the_walk_start_after_backoff_when_the_job_is_missing_or_overflowed(bool overflowed)
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(overflowed
            ? Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(new() { Request = _request, IncompletePartitionsOverflowed = true })
            : Catch<JobStateWithLastHandledEvent, JobStorageError>.FromError(JobStorageError.NotFound));
        _jobsManager.Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));

        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        await _observer.CatchUp();
        _stateStorage.State.NextEventSequenceNumber.ShouldEqual(new EventSequenceNumber(10));
        StartedRequests<CatchUpObserverRequest>().ShouldBeEmpty();

        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddSeconds(-1);
        await _silo.TimerRegistry.FireAllAsync();
        StartedRequests<CatchUpObserverRequest>().Select(request => request.FromEventSequenceNumber).ShouldEqual(new EventSequenceNumber[] { 10UL });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_read_the_list_and_deliver_only_the_unhandled_event_without_a_round(bool reactivate)
    {
        var running = new JobState { Id = _job, Status = JobStatus.Running, Request = _request };
        HasOutstandingJobs(running);
        _jobStorage.GetJob(_job).Returns(Catch<JobState, JobStorageError>.Success(running));
        if (reactivate) await Crash();
        else await _observer.Unsubscribe();
        await Subscribe();
        _jobsManager.ClearReceivedCalls();
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(new IncompletePartition(partition, 10UL, 10UL)));

        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);
        await RunStartedCatchUps();

        _receivedByHealthyClient.ShouldEqual(new EventSequenceNumber[] { 11UL });
    }

    [Fact]
    public async Task should_keep_the_rounds_higher_reach_and_leave_owned_partitions_alone()
    {
        await _observer.PartitionFailed(partition, 10UL, ["failed"], string.Empty);
        await _observer.GetFailedPartitionKeys();
        await _observer.FailedPartitionRecovered(partition, 11UL, 11UL);
        await _observer.PartitionFailed(other_partition, 12UL, ["failed"], string.Empty);
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(new(partition, 10UL, 10UL), new(other_partition, EventSequenceNumber.Unavailable, 10UL)));

        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);

        StartedRequests<CatchUpObserverPartitionRequest>().ShouldBeEmpty();
        IsFailed(other_partition).ShouldBeTrue();
    }

    [Fact]
    public async Task should_not_start_an_already_settled_partition_again_when_the_conclusion_retries()
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(new(partition, 10UL, 10UL), new(other_partition, EventSequenceNumber.Unavailable, 10UL)));
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(10UL, Arg.Any<IEnumerable<EventType>>(), (EventSourceId)other_partition.Value.ToString()!)
            .Returns(GetSequenceNumberError.StorageError, Result<EventSequenceNumber, GetSequenceNumberError>.Success(12UL));
        _failures.FailWrites = true;
        var error = await Cratis.Specifications.Catch.Exception(() => _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable));
        error.ShouldNotBeNull();
        StartedRequests<CatchUpObserverPartitionRequest>().Select(request => request.Key).ShouldEqual(new[] { partition });
        _failures.FailWrites = false;
        await _observer.PartitionCaughtUp(partition, 11UL, 11UL);

        await _observer.CaughtUp(_job, 12UL, EventSequenceNumber.Unavailable);

        StartedRequests<CatchUpObserverPartitionRequest>().Select(request => request.Key).ShouldEqual(new[] { partition, other_partition });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_recover_all_partitions_without_a_reminder_even_when_settlement_reaches_its_limit(bool reactivate)
    {
        var incomplete = Enumerable.Range(13, 35).Select(index =>
        {
            var source = $"partition-{index}";
            _events.Append((ulong)index, source);
            return new IncompletePartition(source, EventSequenceNumber.Unavailable, 10UL);
        }).ToArray();
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(incomplete));
        _jobsManager.Start<IRetryFailedPartition, RetryFailedPartitionRequest>(Arg.Any<RetryFailedPartitionRequest>())
            .Returns(_ => Result<JobId, StartJobError>.Success(JobId.New()));
        _definitionStorage.State = _definitionStorage.State with { Owner = ObserverOwner.Client };
        _observer.SetSubscription(subscription with { Arguments = new ConnectedClient { ConnectionId = "connection", Version = "1.0.0" } });

        await _observer.CaughtUp(_job, 47UL, EventSequenceNumber.Unavailable);
        var started = StartedRequests<CatchUpObserverPartitionRequest>().Select(request => request.Key).ToArray();
        started.Length.ShouldEqual(32);
        _failedPartitionsStorage.State.Partitions.Where(failure => failure.Deferral?.Reason == PartitionDeferralReason.WaitingForClient)
            .Select(failure => failure.Partition).ToHashSet().SetEquals(incomplete.Select(item => item.Partition).Except(started)).ShouldBeTrue();

        if (reactivate)
        {
            await Crash();
            await Subscribe();
        }
        await _silo.TimerRegistry.FireAllAsync();
        started.Concat(StartedRequests<RetryFailedPartitionRequest>().Select(request => request.Key)).ToHashSet()
            .SetEquals(incomplete.Select(item => item.Partition)).ShouldBeTrue();
    }

    async Task ReplayWhoseAnswerIsLost()
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(_job).Returns(Incomplete(new IncompletePartition(partition, 10UL, 10UL)));
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromException<Result<JobId, StartJobError>>(new TimeoutException("The answer was lost")));
        var error = await Cratis.Specifications.Catch.Exception(_observer.Replay);
        error.ShouldNotBeNull();
        HasOutstandingJobs(new JobState
        {
            Id = JobId.New(),
            Status = JobStatus.Running,
            Created = DateTimeOffset.UtcNow,
            Request = StartedRequests<ReplayObserverRequest>().Single()
        });
    }

    Task Subscribe() => _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, subscription.EventTypes, SiloAddress.Zero,
        new ConnectedClient { ConnectionId = "connection", Version = "1.0.0" });

    Catch<JobStateWithLastHandledEvent, JobStorageError> Incomplete(params IncompletePartition[] partitions) =>
        Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(new() { Id = _job, Request = _request, IncompletePartitions = partitions });
}
