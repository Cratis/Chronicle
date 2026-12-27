// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The job sends its report again when the answer to the first one is lost, although the observer took it.
/// </summary>
public class and_the_same_report_comes_again_after_a_live_event : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly JobId _replayJob = JobId.New();

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        _subscriber.OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>())
            .Returns(_ => ObserverSubscriberResult.Ok(43UL));
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)42UL);
        await _observer.Replay();
        await _observer.Replayed(42UL, null, _replayJob);

        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)43UL);
        await _observer.Handle("Something", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 43UL)]);
    }

    async Task Because() => await _observer.Replayed(42UL, null, _replayJob);

    [Fact] void should_have_handled_the_live_event_once() => _subscriber.Received(1).OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_be_active() => _stateStorage.State.RunningState.ShouldEqual(ObserverRunningState.Active);
    [Fact] void should_stay_after_the_live_event() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual((EventSequenceNumber)44UL);
    [Fact] void should_keep_the_live_event_as_the_last_handled() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual((EventSequenceNumber)43UL);
    [Fact] void should_not_be_replaying() => _stateStorage.State.IsReplaying.ShouldBeFalse();
}
