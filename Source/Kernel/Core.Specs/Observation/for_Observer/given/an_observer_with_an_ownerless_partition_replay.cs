// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Recommendations;
using Cratis.Chronicle.Releases;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Monads;
using Orleans.TestKit;
using FailedPartition = Cratis.Chronicle.Concepts.Observation.FailedPartition;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_with_an_ownerless_partition_replay : an_observer_with_subscription_for_specific_event_type
{
    protected static readonly Key _partition = "A";
    protected static readonly EventSequenceNumber _heldBack = 45UL;
    protected static readonly ReadModelIdentifier _readModel = "the-read-model";
    protected ISink _sink;
    protected IRecommendationsManager _recommendationsManager;

    protected virtual ObserverType TypeOfObserver => ObserverType.Reducer;

    protected virtual bool SettleFloorIsReached => true;

    protected virtual IEnumerable<JobState> StoredJobs => [];

    protected virtual bool ReducerIsActive => true;

    protected virtual void BeforeActivation()
    {
    }

    protected override void ConfigureProbes(TestKitSilo silo)
    {
        _recommendationsManager ??= Substitute.For<IRecommendationsManager>();
        silo.AddProbe(_ => _recommendationsManager);
    }

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with
        {
            LastHandledEventSequenceNumber = 50UL,
            NextEventSequenceNumber = 51UL,
            ReplayingPartitions = new HashSet<Key> { _partition },
            PartitionClaims = [new PartitionClaim(_partition, ClaimHolderKind.PartitionReplay, null, new(1UL), _heldBack, [])],
            OwnershipRevision = 1UL
        };
        _definitionStorage.State = _definitionStorage.State with { Type = TypeOfObserver };
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)50UL);

        if (SettleFloorIsReached)
        {
            _clusterReleases.Summarize().Returns(new ClusterReleaseSummary([(ClusterReleaseBoundary.SettleWrites, 1)], 0, 0));
        }

        var reducer = new ReducerDefinition(_observerId.Value, EventSequenceId.Log, [], _readModel, ReducerIsActive, []);
        _eventStoreStorage.Reducers.Get(Arg.Any<ReducerId>()).Returns(Task.FromResult(reducer));
        _eventStoreStorage.Reducers.GetAll().Returns(Task.FromResult<IEnumerable<ReducerDefinition>>([reducer]));
        _sink = Substitute.For<ISink>();
        _eventStoreNamespaceStorage.Sinks.GetWithoutProvisioning(Arg.Any<ReadModelDefinition>()).Returns(Task.FromResult(_sink));
        _sink.GetLastHandledPosition(Arg.Any<Key>()).Returns(Task.FromResult(LastHandledPosition.At(45UL)));
        _jobStorage.GetJobs(Arg.Any<JobQuery>()).Returns(_ => Task.FromResult(Catch<IImmutableList<JobState>>.Success(StoredJobs.ToImmutableList())));

        BeforeActivation();

        // The claims ledger is restored on activation, so the persisted claim has to be in place before it.
        await Crash();
        _observer.SetSubscription(subscription);
    }

    protected async Task RouteAndRepair()
    {
        await _observer.TransitionTo<Routing>();
        await _silo.TimerRegistry.FireAllAsync();
    }

    protected ReplayObserverPartitionRequest ReplayRequest() =>
        new(_observerKey, TypeOfObserver, _partition, EventSequenceNumber.First, EventSequenceNumber.Max, [event_type])
        {
            HeldBackFrom = _heldBack,
            OwnershipEpoch = 1UL
        };

    protected void GivenAnEarlierFailureAt(EventSequenceNumber sequenceNumber, ReplayEpoch? replayEpoch = null, string message = "earlier")
    {
        var failures = new FailedPartitions();
        var failure = failures.RegisterAttempt(_partition, sequenceNumber, [message], string.Empty);
        failure.ReplayEpoch = replayEpoch;
        _failedPartitionsStorage.State = failures;
    }

    protected JobState DispatchedReplayJob(JobId jobId, bool allEventTypes = true, DateTimeOffset? created = null) =>
        new()
        {
            Id = jobId,
            Status = JobStatus.Failed,
            Created = created ?? DateTimeOffset.UtcNow.AddMinutes(1),
            Request = ReplayRequest() with { ReplaysAllEventTypes = allEventTypes },
            StatusChanges = [new() { Status = JobStatus.StartingSteps }]
        };

    protected void GivenRecordedState(JobId jobId, EventSequenceNumber lastHandled, bool handledAllEvents = false)
    {
        _jobStorage.Read<JobStateWithLastHandledEvent>(jobId).Returns(Task.FromResult<Catch<JobStateWithLastHandledEvent, Cratis.Choreography.Storage.Jobs.JobError>>(
            new JobStateWithLastHandledEvent { Id = jobId, LastHandledEventSequenceNumber = lastHandled, HandledAllEvents = handledAllEvents }));
        _jobStepStorage.GetForJob(jobId).Returns(Task.FromResult(Catch<IImmutableList<JobStepState>>.Success(ImmutableList<JobStepState>.Empty)));
    }

    protected IEnumerable<FailedPartition> Failed => _failedPartitionsStorage.State.Partitions;
}
