// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;
using NSubstitute.Extensions;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The observer already counts as active when it subscribes to the queue. The next report must subscribe it, or it handles no
/// live events.
/// </summary>
public class and_the_same_report_comes_again_after_subscribing_to_the_queue_failed : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly JobId _replayJob = JobId.New();
    Exception _firstReport;
    bool _fails;
    bool _onQueue;

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)42UL);
        _appendedEventsQueues.Configure().Subscribe(Arg.Any<ObserverKey>(), Arg.Any<EventTypeSet>(), Arg.Any<ObserverFilters?>())
            .Returns(call =>
            {
                if (_fails) throw new InvalidOperationException("queue unavailable");
                _onQueue = true;
                return new AppendedEventsQueueSubscription(call.Arg<ObserverKey>(), 0);
            });
        await _observer.Replay();

        _fails = true;
        _onQueue = false;
        _firstReport = await Cratis.Specifications.Catch.Exception(() => _observer.Replayed(42UL, null, _replayJob));
        _fails = false;
    }

    async Task Because() => await _observer.Replayed(42UL, null, _replayJob);

    [Fact] void should_have_failed_the_first_report() => _firstReport.ShouldNotBeNull();
    [Fact] void should_subscribe_to_the_queue() => _onQueue.ShouldBeTrue();
    [Fact] void should_be_active() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_keep_the_position_the_replay_reached() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
}
