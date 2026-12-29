// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;

namespace Cratis.Chronicle.Observation.for_Observer.when_restarting_after_a_partition_retry;

public class and_a_partial_recovery_read_past_another_partition : given.a_retry_and_an_event_the_observer_has_not_been_told_about
{
    void Establish()
    {
        _events.Append(44, partition.Value.ToString()!);

        // The partition is still failed after a partial recovery, so routing asks the key index whether another one has events.
        var index = Substitute.For<IObserverKeyIndex>();
        index.GetKeys(Arg.Any<EventSequenceNumber>()).Returns(call => new ObserverKeysForTesting(
            [.. _events.Between(call.Arg<EventSequenceNumber>(), EventSequenceNumber.Max, null).Select(_ => (Key)_.Context.EventSourceId.Value).Distinct()]));
        var indexes = Substitute.For<IObserverKeyIndexes>();
        indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(index);
        _eventStoreNamespaceStorage.ObserverKeyIndexes.Returns(indexes);
    }

    async Task Because()
    {
        await _observer.FailedPartitionPartiallyRecovered(partition, 44UL);
        await RestartAndCatchUp();
    }

    [Fact] void should_handle_the_other_partition_after_restart() => _receivedByHealthyClient.ShouldContain(_undelivered);
}
