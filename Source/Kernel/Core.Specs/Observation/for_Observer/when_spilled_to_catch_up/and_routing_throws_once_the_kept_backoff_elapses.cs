// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;
using LookupResult = Cratis.Monads.Result<Cratis.Chronicle.Concepts.Events.EventSequenceNumber, Cratis.Chronicle.EventSequences.GetSequenceNumberError>;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_routing_throws_once_the_kept_backoff_elapses : given.an_observer_that_rejoined_the_queue_without_moving
{
    bool _throw;
    Exception _firstTick;

    async Task Establish()
    {
        // A pending failed partition keeps the watchdog from looking for a stranded subscription.
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ => new ObserverKeysForTesting(["failed", "healthy"]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);
        await _observer.PartitionFailed((Key)"failed", 1UL, ["Failed"], "Stack");
        await ConcludeWithoutMovingWhileOffTheQueue();
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>())
            .Returns(_ => _throw
                ? Task.FromException<LookupResult>(new TimeoutException())
                : Task.FromResult<LookupResult>((EventSequenceNumber)1UL));
        _jobsManager.ClearReceivedCalls();
        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddSeconds(-1);
    }

    async Task Because()
    {
        _throw = true;
        _firstTick = await Catch.Exception(_observer.RunWatchdogAsync);
        await _observer.RunWatchdogAsync();
        _throw = false;
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_report_the_failure() => _firstTick.ShouldBeOfExactType<TimeoutException>();
    [Fact] void should_rejoin_the_physical_queue() => _queued.ShouldBeTrue();
    [Fact] async Task should_start_exactly_one_catch_up() =>
        await _jobsManager.Received(1).Start<ICatchUpObserver, CatchUpObserverRequest>(Arg.Any<CatchUpObserverRequest>());
}
