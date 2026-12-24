// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_many;

public class and_storage_reports_the_numbers_of_its_own_batch_as_taken : given.an_append_with_settlement
{
    void Establish() => _reportTakenAfterFirstWrite = true;

    async Task Because() => await AppendBatch();

    [Fact] void should_succeed() => _batchResult.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_stored_numbers() => _batchResult.SequenceNumbers.ShouldContainOnly((EventSequenceNumber)0UL, (EventSequenceNumber)1UL);
    [Fact] void should_store_each_event_once() => _log.Events.Count.ShouldEqual(2);
    [Fact] void should_write_once() => _writes.ShouldEqual(1);
    [Fact] void should_update_the_tail_of_the_event_type() => _stateStorage.State.TailSequenceNumberPerEventType[new EventTypeId("BatchEvent")].ShouldEqual((EventSequenceNumber)1UL);
    [Fact] async Task should_continue_after_the_stored_numbers() => (await _eventSequence.GetNextSequenceNumber()).ShouldEqual((EventSequenceNumber)2UL);
    [Fact] async Task should_notify_observers_once() => await _appendedEventsQueues.Received(1).Enqueue(Arg.Is<IEnumerable<AppendedEvent>>(events => events.Count() == 2));
    [Fact] void should_index_each_event_once() => _constraintIndexSequenceNumbers.ShouldContainOnly((EventSequenceNumber)0UL, (EventSequenceNumber)1UL);
}
