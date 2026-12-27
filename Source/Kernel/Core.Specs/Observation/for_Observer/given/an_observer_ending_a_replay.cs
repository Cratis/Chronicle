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
/// The observer is replaying up to event 42, and its replay job is about to report the end.
/// </summary>
public class an_observer_ending_a_replay : an_observer_with_subscription_for_specific_event_type
{
    protected static readonly JobId _replayJob = JobId.New();
    protected readonly faultable_observer_state_storage _faultable = new();
    protected Func<bool> _tailCannotBeRead = () => false;
    protected Func<Task> _whenSubscribing = () => Task.CompletedTask;
    protected int _subscriptions;
    protected bool _isOnTheQueue;

    public an_observer_ending_a_replay() =>
        _silo.Options.StorageFactory = type => type == typeof(ObserverState) ? _faultable : null!;

    protected override ObserverState PersistedObserverState => _faultable.Persisted!;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.Configure().GetTailSequenceNumber()
            .Returns(_ => _tailCannotBeRead() ? throw new InvalidOperationException("sequence unavailable") : (EventSequenceNumber)42UL);
        _appendedEventsQueues.Configure().Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(async call =>
            {
                await _whenSubscribing();
                _subscriptions++;
                _isOnTheQueue = true;
                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        _appendedEventsQueues.Configure().Unsubscribe(Arg.Any<AppendedEventsQueueSubscription>())
            .Returns(_ =>
            {
                _isOnTheQueue = false;
                return Task.CompletedTask;
            });
        await _observer.Replay();
        _subscriptions = 0;
        _isOnTheQueue = false;
    }

    protected Task ReportEndOfReplay() => _observer.Replayed(42UL, null, _replayJob);

    protected Task<Exception?> FailToReportEndOfReplay() => Cratis.Specifications.Catch.Exception(ReportEndOfReplay);
}
