// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.Jobs.for_ReplayObserverPartition;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using Microsoft.Extensions.Logging.Abstractions;
using Orleans.TestKit;
using Orleans.Utilities;
using JobStorageError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed.given;

public class an_observer_and_a_partition_replay_job : for_Observer.given.an_observer
{
    protected static readonly EventType _eventType = new("order-placed", EventTypeGeneration.First);
    protected readonly Key _partition = "failed-partition";
    JobStepId _stepId;
    bool _subscribed;

    /// <summary>
    /// Gets or sets what happens after the job has stored its proof and before the observer uses it.
    /// </summary>
    protected Func<Task> WhenProofIsStored { get; set; } = () => Task.CompletedTask;

    /// <summary>
    /// Gets or sets the type of the observer when it does not observe every event type.
    /// </summary>
    protected ObserverType Type { get; set; } = ObserverType.Reactor;

    protected bool PartitionIsFailed => _failedPartitionsStorage.State.IsFailed(_partition);
    protected bool PartitionIsHeld => _stateStorage.State.ReplayingPartitions.Contains(_partition);

    void Establish()
    {
        _failedPartitionsStorage.State.RegisterAttempt(_partition, EventSequenceNumber.Unavailable, [], string.Empty);
        _failedPartitionsStorage.State.Quarantine(_partition);
        _stateStorage.State = _stateStorage.State with { FailedPartitionCount = 1 };
    }

    protected async Task<TestableReplayObserverPartition> StartReplay(bool wildcard, bool stepAlreadyCounted = false, bool failProofWrite = false, ObserverFilters? filters = null, bool queued = false)
    {
        if (!_subscribed)
        {
            if (wildcard)
            {
                GivenRegisteredTypes(_eventType);
                await _observer.SubscribeToAllEvents<NullObserverSubscriber>(ObserverType.Reactor, SiloAddress.Zero);
            }
            else
            {
                await Subscribe(filters);
            }
            _subscribed = true;
        }

        var jobId = JobId.New();
        var precedingJob = queued ? JobId.New() : jobId;
        _stepId = JobStepId.New();
        ReplayObserverPartitionRequest? request = null;
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Do<ReplayObserverPartitionRequest>(value => request = value))
            .Returns(Result<JobId, StartJobError>.Success(precedingJob), Result<JobId, StartJobError>.Success(jobId));
        if (queued)
        {
            await _observer.ReplayPartitionTo(_partition, EventSequenceNumber.First);
            var epoch = request!.OwnershipEpoch;
            await _observer.ReplayPartition(_partition);
            await _observer.PartitionReplayed(_partition, EventSequenceNumber.First, EventSequenceNumber.First, [], epoch, precedingJob);
        }
        else
        {
            await _observer.ReplayPartition(_partition);
        }
        request.ShouldNotBeNull();
        PartitionIsHeld.ShouldBeTrue();

        var jobSilo = new TestKitSilo();
        var jobTypes = Substitute.For<IJobTypes>();
        jobTypes.GetFor(Arg.Any<Type>()).Returns(Result<JobType, IJobTypes.GetForError>.Success(new JobType("ReplayObserverPartition")));
        var jobsStorage = Substitute.For<IJobsStorage>();
        jobsStorage.GetFor(_observerKey.EventStore, _observerKey.Namespace).Returns(new JobsStorage(_jobStorage, _jobStepStorage));
        jobSilo.AddService(jobsStorage);
        jobSilo.AddService(_storage);
        jobSilo.AddService(_observerServiceClient);
        jobSilo.AddService(_loggerFactory);
        jobSilo.AddService(jobTypes);
        jobSilo.AddService(new JsonSerializerOptions());
        jobSilo.AddService(NullLogger<IJob>.Instance);
        jobSilo.AddService(NullLogger<ObserverManager<IJobObserver>>.Instance);
        jobSilo.AddProbe<IObserver>(_ => _observer);
        jobSilo.AddProbe<IHandleEventsForPartition>(_ => Substitute.For<IHandleEventsForPartition>());

        var activeSteps = stepAlreadyCounted
            ? ImmutableList<JobStepState>.Empty
            : ImmutableList.Create(new JobStepState
            {
                Id = new(jobId, _stepId),
                Type = typeof(IHandleEventsForPartition),
                Status = JobStepStatus.Running,
                IsPrepared = true
            });
        _jobStepStorage.GetForJob(jobId, Arg.Any<JobStepStatus[]>()).Returns(Catch<IImmutableList<JobStepState>>.Success(activeSteps));
        IReadOnlyDictionary<JobStepStatus, int> counts = stepAlreadyCounted
            ? new Dictionary<JobStepStatus, int>()
            : new Dictionary<JobStepStatus, int> { [JobStepStatus.Running] = 1 };
        _jobStepStorage.CountByStatus(jobId).Returns(Catch<IReadOnlyDictionary<JobStepStatus, int>>.Success(counts));

        var jobStateStorage = jobSilo.StorageManager.GetStorage<JobStateWithLastHandledEvent>(typeof(TestableReplayObserverPartition).FullName!);
        var state = jobStateStorage.State;
        state.Id = jobId;
        state.Request = request!;
        state.Created = DateTimeOffset.UtcNow;
        state.Status = JobStatus.Running;
        state.Progress = new() { TotalSteps = 1, SuccessfulSteps = stepAlreadyCounted ? 1 : 0 };
        state.StatusChanges =
        [
            new() { Status = JobStatus.StartingSteps, Occurred = state.Created },
            new() { Status = JobStatus.Running, Occurred = state.Created }
        ];

        // Keep an independent snapshot for the observer's storage read: it must not see the job's unwritten state.
        var persisted = Snapshot(state);
        if (queued) _jobStorage.GetJob(jobId).Returns(_ => Catch<JobState, JobStorageError>.Success(persisted));
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(_ => Catch<JobStateWithLastHandledEvent, JobStorageError>.Success(persisted));
        var job = await jobSilo.CreateGrainAsync<TestableReplayObserverPartition>(jobId.Value, new JobKey(_observerKey.EventStore, _observerKey.Namespace));
        job.WriteStateForTesting = async written =>
        {
            if (failProofWrite && written is { Status: JobStatus.Running, AllReadEventsAcknowledged: true })
            {
                failProofWrite = false;
                throw new InvalidOperationException("injected proof write failure");
            }
            persisted = Snapshot(written);
            if (!written.AllReadEventsAcknowledged) return;

            var whenProofIsStored = WhenProofIsStored;
            WhenProofIsStored = () => Task.CompletedTask;
            await whenProofIsStored();
        };
        return job;
    }

    protected Task Subscribe(ObserverFilters? filters) =>
        _observer.Subscribe<NullObserverSubscriber>(Type, [_eventType], SiloAddress.Zero, filters: filters);

    protected void GivenRegisteredTypes(params EventType[] types) => _eventTypesStorage.GetLatestForAllEventTypes()
        .Returns(Task.FromResult<IEnumerable<EventTypeSchema>>(types.Select(type => new EventTypeSchema(type, EventTypeOwner.Client, EventTypeSource.Code, new JsonSchema())).ToArray()));

    protected Task CompleteStep(TestableReplayObserverPartition job, bool acknowledged = true, ObserverFilters? filtersApplied = null, bool readModelReplaced = false) =>
        CompleteStep(job, new HandleEventsForPartitionResult(acknowledged ? 42UL : 41UL)
        {
            LastScannedEventSequenceNumber = 42UL,
            AllReadEventsAcknowledged = acknowledged,
            ReadModelReplaced = readModelReplaced,
            EventTypesRead = [_eventType],
            FiltersApplied = ObserverDurableSubscriptionFilters.From(filtersApplied ?? ObserverFilters.None)
        });

    async Task CompleteStep(TestableReplayObserverPartition job, HandleEventsForPartitionResult result) =>
        (await job.OnStepSucceeded(_stepId, JobStepResult.Succeeded(result))).IsSuccess.ShouldBeTrue();

    static JobStateWithLastHandledEvent Snapshot(JobStateWithLastHandledEvent state) => new()
    {
        Id = state.Id,
        Request = state.Request,
        Created = state.Created,
        Status = state.Status,
        Progress = new() { TotalSteps = state.Progress.TotalSteps, SuccessfulSteps = state.Progress.SuccessfulSteps },
        HandledAllEvents = state.HandledAllEvents,
        AllReadEventsAcknowledged = state.AllReadEventsAcknowledged,
        ReadModelReplaced = state.ReadModelReplaced,
        EventTypesRead = state.EventTypesRead.ToArray(),
        FiltersApplied = state.FiltersApplied
    };
}
