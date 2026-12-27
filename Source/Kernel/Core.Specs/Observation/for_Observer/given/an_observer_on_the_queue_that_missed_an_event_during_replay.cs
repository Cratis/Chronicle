// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Observation;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// The replay has ended and the observer had subscribed to the queue and asked for routing for an event it missed, but storing
/// that it observes failed. It is on the queue, and the routing never ran.
/// </summary>
public class an_observer_on_the_queue_that_missed_an_event_during_replay : an_observer_with_subscription_for_specific_event_type
{
    protected static readonly JobId _replayJob = JobId.New();
    protected readonly faultable_observer_state_storage _faultable = new();
    protected Exception _firstReport;
    protected int _subscriptions;
    protected int _subscriptionsByFirstReport;
    protected int _lookupsThatFindTheEvent;

    public an_observer_on_the_queue_that_missed_an_event_during_replay() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.Configure().GetTailSequenceNumber().Returns(_ => (EventSequenceNumber)(_subscriptions > 0 ? 43UL : 42UL));
        _eventSequence.Configure().GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => Result<EventSequenceNumber, GetSequenceNumberError>.Success(_subscriptions > 0 && _lookupsThatFindTheEvent-- > 0 ? (EventSequenceNumber)43UL : EventSequenceNumber.Unavailable));
        _appendedEventsQueues.Configure().Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(call =>
            {
                _subscriptions++;
                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        await _observer.Replay();

        _subscriptions = 0;
        _lookupsThatFindTheEvent = 1;
        _faultable.FailNextWriteOf(ObserverRunningState.Active, new InvalidOperationException("storage unavailable"));
        _firstReport = await Cratis.Specifications.Catch.Exception(() => _observer.Replayed(42UL, null, _replayJob));
        _subscriptionsByFirstReport = _subscriptions;
        _appendedEventsQueues.ClearReceivedCalls();
    }
}
