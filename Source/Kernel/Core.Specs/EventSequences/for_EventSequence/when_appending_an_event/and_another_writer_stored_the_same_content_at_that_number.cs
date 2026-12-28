// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_another_writer_stored_the_same_content_at_that_number : given.an_append_with_settlement
{
    void Establish() => _anotherWriterStoresTheSameContent = true;

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_stored_number() => _result.SequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
    [Fact] void should_store_the_events_of_both_writers() => _log.Events.Count.ShouldEqual(2);
}
