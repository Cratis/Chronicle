// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_a_publication;

public class and_the_outcome_is_unknown_and_it_was_stored : given.a_publication_with_an_unknown_append_outcome
{
    void Establish() => _storedInSlot = _own;

    async Task Because() => _result = await Publish();

    [Fact] void should_succeed() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_slot_it_was_stored_in() => _result.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
}
