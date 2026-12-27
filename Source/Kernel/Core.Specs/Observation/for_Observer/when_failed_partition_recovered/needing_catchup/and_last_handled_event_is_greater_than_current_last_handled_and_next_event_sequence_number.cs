// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Observation.for_Observer.given;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
namespace Cratis.Chronicle.Observation.for_Observer.when_failed_partition_recovered.needing_catchup;

public class and_last_handled_event_is_greater_than_current_last_handled_and_next_event_sequence_number : given.all_dependencies
{
    static EventSequenceNumber _newSequenceNumber;

    void Establish()
    {
        _newSequenceNumber = _nextEventSequenceNumber.Next();
        var otherEvent = AppendedEvent.EmptyWithEventSequenceNumber(_nextEventSequenceNumber);
        otherEvent = otherEvent with { Context = otherEvent.Context with { EventSourceId = "other-partition" } };
        _eventSequenceStorage.GetRange(_nextEventSequenceNumber, _newSequenceNumber, eventTypes: Arg.Any<IEnumerable<EventType>?>())
            .Returns(_ => Task.FromResult<IEventCursor>(new an_event_cursor_that_reads_once([otherEvent], null)));
        EventSequenceHasNextEvent(_newSequenceNumber);
    }

    async Task Because() => await _observer.FailedPartitionRecovered(_partition, _newSequenceNumber);

    [Fact] void should_write_state_twice() => _storageStats.Writes.ShouldEqual(2);
    [Fact] void should_write_failed_partitions_state_once() => _failedPartitionsStorageStats.Writes.ShouldEqual(1);
    [Fact] void should_remove_partition_from_failed_partitions() => _failedPartitionsStorage.State.Partitions.Select(_ => _.Partition).ShouldNotContain(_partition);
    [Fact] void should_decrement_failed_partition_count() => _stateStorage.State.FailedPartitionCount.ShouldEqual(FailedPartitionCount.Zero);
    [Fact] void should_contain_partition_in_catching_up_partition() => _stateStorage.State.CatchingUpPartitions.ShouldContain(_partition);
    [Fact] void should_update_last_handled_event_sequence_number() => _stateStorage.State.LastHandledEventSequenceNumber.ShouldEqual(_newSequenceNumber);
    [Fact] void should_leave_next_at_the_other_partition() => _stateStorage.State.NextEventSequenceNumber.ShouldEqual(_nextEventSequenceNumber);
    [Fact] void should_start_catchup_job() => CheckStartedCatchupJob(_newSequenceNumber);
}
