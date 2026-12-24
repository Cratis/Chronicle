// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_the_event_that_took_the_number_can_only_be_read_later : given.an_append_with_settlement
{
    void Establish()
    {
        _anotherWriterStoresTheSameContent = true;
        _emptyProbes = 1;
    }

    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_stored_number() => _result.SequenceNumber.ShouldEqual((EventSequenceNumber)1UL);
}
