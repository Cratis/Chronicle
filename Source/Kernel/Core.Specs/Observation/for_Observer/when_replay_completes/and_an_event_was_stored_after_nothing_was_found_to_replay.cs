// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.for_Observer.when_replay_completes;

/// <summary>
/// The event is not in the replay, and the observer does not handle it while it replays, so only catching up may apply it.
/// </summary>
public class and_an_event_was_stored_after_nothing_was_found_to_replay : given.an_observer_with_subscription_for_specific_event_type
{
    static readonly JobId _replayJob = JobId.New();

    async Task Establish()
    {
        _jobsManager.Start<IReplayObserver, ReplayObserverRequest>(Arg.Any<ReplayObserverRequest>())
            .Returns(Task.FromResult(Result<JobId, StartJobError>.Success(_replayJob)));
        await _observer.Replay();

        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)42UL);
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(EventSequenceNumber.First, Arg.Any<IEnumerable<EventType>>()).Returns((EventSequenceNumber)42UL);
        await _observer.Handle("Something", [AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(event_type, 42UL)]);
    }

    async Task Because() => await _observer.Replayed(EventSequenceNumber.Unavailable, null, _replayJob);

    [Fact] void should_not_handle_the_event_while_replaying() => _subscriber.DidNotReceive().OnNext(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>(), Arg.Any<ObserverSubscriberContext>());
    [Fact] void should_catch_up_once_from_the_first_event() => _jobsManager.Received(1)
        .Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Is<CatchUpObserverRequest>(_ => _.FromEventSequenceNumber == EventSequenceNumber.First));
}
