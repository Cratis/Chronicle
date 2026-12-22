// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using NSubstitute.Extensions;
using JobError = Cratis.Choreography.Storage.Jobs.JobError;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class an_observer_with_events_held_back_during_partition_replay : an_observer_with_subscription_for_specific_event_type
{
    protected static readonly Key _partition = "held-partition";
    protected static readonly EventSequenceNumber _heldBackPosition = 45UL;

    readonly snapshotting_observer_state_storage _snapshotStorage = new();
    ReplayObserverPartitionRequest _refusedReplayRequest;
    ObserverState? _handoverSnapshot;

    public an_observer_with_events_held_back_during_partition_replay() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _snapshotStorage : null!;

    protected override ObserverState PersistedObserverState => _handoverSnapshot ?? _snapshotStorage.PersistedState;
    protected override bool HeldBackFloorIsReached => true;
    protected bool FailureWasPersistedAtHandover { get; private set; }

    async Task Establish()
    {
        _stateStorage.State = _stateStorage.State with { LastHandledEventSequenceNumber = 44UL, NextEventSequenceNumber = _heldBackPosition };
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)50UL);
        _jobStorage.GetJob(Arg.Any<JobId>()).Returns(Catch<JobState, JobError>.FromError(JobError.NotFound));
        _jobsManager.Start<IReplayObserverPartition, ReplayObserverPartitionRequest>(Arg.Do<ReplayObserverPartitionRequest>(request => _refusedReplayRequest = request))
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        _subscriber.OnNext((Key)"other-partition", Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(50UL));

        await _observer.ReplayPartition(_partition);
        await _observer.Handle(_partition, [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, _heldBackPosition)]);
        await _observer.Handle("other-partition", Enumerable.Range(46, 5)
            .Select(number => AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, (ulong)number)));

        PersistedObserverState.ReplayingPartitions.ShouldContain(_partition);
        PersistedObserverState.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)51UL);
        _refusedReplayRequest.HeldBackFrom.ShouldEqual(_heldBackPosition);
    }

    protected async Task InterruptHandover()
    {
        var interruption = new IOException();
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(_ => Interrupt<Result<EventSequenceNumber, GetSequenceNumberError>>());
        _jobsManager.Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(_ => Interrupt<Result<JobId, StartJobError>>());

        try
        {
            await _observer.ReleaseRefusedPartitionReplay(_partition, _refusedReplayRequest.HeldBackFrom, _refusedReplayRequest.OwnershipEpoch);
        }
        catch (IOException error) when (ReferenceEquals(error, interruption))
        {
        }

        CaptureStorageAtInterruption();

        Task<T> Interrupt<T>()
        {
            CaptureStorageAtInterruption();
            return Task.FromException<T>(interruption);
        }
    }

    protected void RestoreCatchUpAdmission()
    {
        _jobsManager.Configure().Start<ICatchUpObserverPartition, CatchUpObserverPartitionRequest>(Arg.Any<CatchUpObserverPartitionRequest>())
            .Returns(Result<JobId, StartJobError>.Success(JobId.New()));
        _eventSequence.Configure().GetNextSequenceNumberGreaterOrEqualTo(
            Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>(), (EventSourceId)_partition)
            .Returns(call => call.Arg<EventSequenceNumber>() <= _heldBackPosition ? _heldBackPosition : EventSequenceNumber.Unavailable);
    }

    void CaptureStorageAtInterruption()
    {
        if (_handoverSnapshot is not null) return;
        _handoverSnapshot = _snapshotStorage.PersistedState;
        FailureWasPersistedAtHandover = _failedPartitionsStorageStats.Writes > 0 && _failedPartitionsStorage.State.IsFailed(_partition);
    }
}
