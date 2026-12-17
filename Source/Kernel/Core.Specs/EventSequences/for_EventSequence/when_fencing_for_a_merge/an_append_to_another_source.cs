// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_fencing_for_a_merge;

public class an_append_to_another_source : given.an_event_sequence
{
    AppendResult _result;

    async Task Establish() => await _eventSequence.FenceForMerge(Guid.NewGuid(), ["unrelated-source"]);
    async Task Because() => _result = await AppendAnEvent();

    [Fact] void should_append_the_event() => _result.IsSuccess.ShouldBeTrue();
    [Fact] async Task should_advance_the_log() => (await _eventSequence.GetNextSequenceNumber()).ShouldEqual(EventSequenceNumber.First.Next());
}
