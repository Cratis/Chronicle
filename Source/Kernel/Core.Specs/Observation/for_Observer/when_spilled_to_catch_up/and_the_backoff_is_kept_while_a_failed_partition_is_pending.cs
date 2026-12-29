// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_spilled_to_catch_up;

public class and_the_backoff_is_kept_while_a_failed_partition_is_pending : given.an_observer_that_rejoined_the_queue_without_moving
{
    TimeSpan _backoff;
    int _catchUpsDuringBackoff;

    async Task Establish()
    {
        // The waiting event belongs to a healthy partition, so catch-up has work to do.
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(_ => new ObserverKeysForTesting(["failed", "healthy"]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);
        await _observer.PartitionFailed((Key)"failed", 1UL, ["Failed"], "Stack");
        for (var lap = 0; lap < 8; lap++)
        {
            await ConcludeWithoutMovingWhileOffTheQueue();
        }

        _backoff = _observer.CatchUpBackoffUntil - DateTimeOffset.UtcNow;
        _jobsManager.ClearReceivedCalls();
    }

    async Task Because()
    {
        await _observer.RunWatchdogAsync();
        _catchUpsDuringBackoff = StartedCatchUps();
        _observer.CatchUpBackoffUntil = DateTimeOffset.UtcNow.AddSeconds(-1);
        await _observer.RunWatchdogAsync();
    }

    [Fact] void should_not_back_off_for_longer_than_a_watchdog_interval() => (_backoff <= TimeSpan.FromSeconds(60)).ShouldBeTrue();
    [Fact] void should_not_catch_up_during_the_backoff() => _catchUpsDuringBackoff.ShouldEqual(0);
    [Fact] void should_catch_up_once_the_backoff_elapses() => StartedCatchUps().ShouldEqual(1);
    [Fact] void should_rejoin_the_physical_queue() => _queued.ShouldBeTrue();

    int StartedCatchUps() => _jobsManager.ReceivedCalls().Count(_ => _.GetArguments() is [CatchUpObserverRequest, ..]);
}
