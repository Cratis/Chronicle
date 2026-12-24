// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Observation.Jobs;
using Cratis.Chronicle.Storage.Keys;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation.States.for_Observing.given;

public class an_observing_state_behind_with_a_failed_partition : an_observing_state
{
    protected static readonly Key _failedPartition = "failed";
    protected IObserverKeyIndexes _indexes;
    protected IObserverKeyIndex _index;

    void Establish()
    {
        _storedState = _storedState with { NextEventSequenceNumber = 5UL };
        _observer.HasFailedPartitions().Returns(true);
        _observer.GetFailedPartitionKeys().Returns([_failedPartition]);
        _eventSequence.GetTailSequenceNumber().Returns((EventSequenceNumber)10UL);
        NextEventIs((EventSequenceNumber)5UL);

        _index = Substitute.For<IObserverKeyIndex>();
        _indexes = Substitute.For<IObserverKeyIndexes>();
        _indexes.GetFor(Arg.Any<ObserverKey>(), Arg.Any<ObserverReaderScope>()).Returns(_index);
        _storage.GetEventStore(_eventStoreName).GetNamespace(_eventStoreNamespace).ObserverKeyIndexes.Returns(_indexes);
        WaitingAre(_failedPartition);
    }

    protected void WaitingAre(params Key[] partitions) =>
        _index.GetKeys(5UL).Returns(new ObserverKeysForTesting(partitions));

    protected void NextEventIs(Result<EventSequenceNumber, GetSequenceNumberError> next) =>
        _eventSequence.GetNextSequenceNumberGreaterOrEqualTo(Arg.Any<EventSequenceNumber>(), Arg.Any<IEnumerable<EventType>>()).Returns(next);
}
