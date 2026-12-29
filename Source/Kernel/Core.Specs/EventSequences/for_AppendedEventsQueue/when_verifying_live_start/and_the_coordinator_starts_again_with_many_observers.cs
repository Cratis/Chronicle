// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.EventSequences.for_AppendedEventsQueue.when_verifying_live_start;

/// <summary>
/// The coordinator is also collected when no events are appended, so this is the cost of an ordinary start.
/// </summary>
public class and_the_coordinator_starts_again_with_many_observers : given.a_queue_behind_its_coordinator
{
    const int ObserverCount = 25;
    int _readsWhileDelivering;
    int _readsAfterStart;
    int _readsForNextBatch;

    async Task Establish()
    {
        ObserverIsAt(103);
        foreach (var index in Enumerable.Range(1, ObserverCount - 1))
        {
            var key = KeyOf($"observer-{index}");
            var observer = ObserverFor(key);
            observer.GetState().Returns(new ObserverState { NextEventSequenceNumber = 103UL, RunningState = ObserverRunningState.Active });
            observer.Handle(Arg.Any<Key>(), Arg.Any<IEnumerable<AppendedEvent>>()).Returns(callInfo =>
            {
                Interlocked.Add(ref _handledEvents, callInfo.Arg<IEnumerable<AppendedEvent>>().Count());
                return Task.CompletedTask;
            });
            await _queue.Subscribe(key, [_eventType], LiveFilters);
        }

        await HandOver(MatchingAt(105));
        _events.ClearReceivedCalls();
        await HandOver(MatchingAt(106));
        _readsWhileDelivering = Reads();
    }

    async Task Because()
    {
        _events.ClearReceivedCalls();
        await StartCoordinatorAgain();
        await HandOver(MatchingAt(107));
        _readsAfterStart = Reads();
        await HandOver(MatchingAt(108));
        _readsForNextBatch = Reads() - _readsAfterStart;
    }

    int Reads() => _events.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(_events.GetRange));

    [Fact] void should_not_read_while_batches_follow_each_other() => _readsWhileDelivering.ShouldEqual(0);
    [Fact] void should_read_once_for_each_observer_after_the_start() => _readsAfterStart.ShouldEqual(ObserverCount);
    [Fact] void should_not_read_for_the_next_batch() => _readsForNextBatch.ShouldEqual(0);
    [Fact] void should_deliver_every_batch_to_every_observer() => _handledEvents.ShouldEqual(4 * ObserverCount);
}
