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

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The observer had subscribed to the queue and left it again for an event it missed, and that routing failed. The next report
/// must bring it back on the queue, or it handles no live events.
/// </summary>
public class and_the_same_report_comes_again_after_routing_for_a_missed_event_could_not_be_saved : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly JobId _replayJob = JobId.New();
    readonly given.faultable_observer_state_storage _faultable = new();
    Exception _firstReport;
    bool _missesAnEvent;
    bool _isReported;
    int _subscriptions;
    int _subscriptionsByFirstReport;

    public and_the_same_report_comes_again_after_routing_for_a_missed_event_could_not_be_saved() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.Configure().GetTailSequenceNumber().Returns(_ => (EventSequenceNumber)(_subscriptions > 0 ? 43UL : 42UL));
        _eventSequence.Configure().GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ =>
            {
                // The event is redacted before the next lookup, so routing has nothing to catch up on.
                var next = _missesAnEvent ? (EventSequenceNumber)43UL : EventSequenceNumber.Unavailable;
                _missesAnEvent = false;
                return Result<EventSequenceNumber, GetSequenceNumberError>.Success(next);
            });
        _appendedEventsQueues.Configure().Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(call =>
            {
                _subscriptions++;
                if (_isReported && _subscriptions == 1)
                {
                    _missesAnEvent = true;

                    // Routing is stored as the unknown running state.
                    _faultable.FailNextWriteOf(ObserverRunningState.Unknown, new InvalidOperationException("storage unavailable"));
                }

                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        await _observer.Replay();

        _subscriptions = 0;
        _isReported = true;
        _firstReport = await Cratis.Specifications.Catch.Exception(() => _observer.Replayed(42UL, null, _replayJob));
        _subscriptionsByFirstReport = _subscriptions;
    }

    async Task Because() => await _observer.Replayed(42UL, null, _replayJob);

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_have_been_on_the_queue_once_during_the_first_report() => _subscriptionsByFirstReport.ShouldEqual(1);
    [Fact] void should_subscribe_to_the_queue_again() => _subscriptions.ShouldEqual(2);
    [Fact] void should_be_active() => _faultable.Persisted!.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_continue_after_the_redacted_event() => _faultable.Persisted!.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)44UL);
}
