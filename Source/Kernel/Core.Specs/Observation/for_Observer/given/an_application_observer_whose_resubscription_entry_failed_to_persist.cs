// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Observation;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// An application observer with one quarantined partition that subscribed successfully and then re-subscribed while
/// the write entering in-flight catch-up failed. The state machine has left <see cref="Observing"/>, so the queue
/// subscription is gone, and the transition onward to routing was dropped with the failed write.
/// </summary>
public class an_application_observer_whose_resubscription_entry_failed_to_persist : an_observer
{
    protected static readonly EventType _eventType = new("d9a13e10-21a4-4cfc-896e-fda8dfeb79bb", EventTypeGeneration.First);
    protected static readonly EventSequenceNumber _nextSequenceNumber = 43UL;
    protected readonly snapshotting_observer_state_storage _snapshottingStateStorage = new();
    protected readonly FailedPartition _quarantinedPartition = new() { Partition = (Key)"quarantined-partition", IsQuarantined = true };
    protected Exception? _resubscriptionError;
    protected Type? _stateAfterFailedResubscription;
    protected ObserverRunningState _persistedAfterFailedResubscription;
    protected bool _onQueue;
    protected bool _onQueueAfterFailedResubscription;

    public an_application_observer_whose_resubscription_entry_failed_to_persist()
    {
        _snapshottingStateStorage.PersistedState = ObserverState.Empty with
        {
            LastHandledEventSequenceNumber = 42UL,
            NextEventSequenceNumber = _nextSequenceNumber
        };
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _snapshottingStateStorage : null!;
    }

    async Task Establish()
    {
        _failedPartitionsStorage.State = new FailedPartitions { Partitions = [_quarantinedPartition] };
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(ObserverSubscriberResult.Ok(_nextSequenceNumber));
        _appendedEventsQueues.Configure().Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(call =>
            {
                _onQueue = true;
                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        _appendedEventsQueues.Configure().SubscribeToAllEventTypes(Arg.Any<ObserverKey>(), Arg.Any<ObserverFilters?>())
            .Returns(call =>
            {
                _onQueue = true;
                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        _appendedEventsQueues.Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>()).Returns(_ =>
        {
            _onQueue = false;
            return Task.CompletedTask;
        });
        _appendedEventsQueues.Configure().IsSubscribed(Arg.Any<ObserverKey>()).Returns(_ => _onQueue);

        await Subscribe();
        (await _observer.GetCurrentState()).ShouldBeOfExactType<Observing>();
        _onQueue.ShouldBeTrue();

        _snapshottingStateStorage.FailNextWriteOf(ObserverRunningState.Unknown, new TimeoutException());
        _resubscriptionError = await Catch.Exception(Subscribe);
        _stateAfterFailedResubscription = (await _observer.GetCurrentState()).GetType();
        _persistedAfterFailedResubscription = _snapshottingStateStorage.PersistedState.RunningState;
        _onQueueAfterFailedResubscription = _onQueue;
        _appendedEventsQueues.ClearReceivedCalls();
        _jobsManager.ClearReceivedCalls();
    }

    protected virtual Task Subscribe() => _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, [_eventType], SiloAddress.Zero);
}
