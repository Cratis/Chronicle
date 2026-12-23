// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class a_routed_single_source_batch_with_static_and_call_tags : given.an_event_sequence_with_metadata_and_static_tags
{
    async Task Because() => await _eventSequence.AppendMany(
        _source,
        [new FirstEvent("one"), new SecondEvent("two")],
        "Payments",
        "September",
        "Account",
        tags: ["call", "call"]);

    [Fact] void should_capture_the_batch_tags_for_the_first_event() => _notifications[0].SubmittedTags.ToArray().ShouldEqual(["first", "second", "call", "call"]);
    [Fact] void should_capture_the_batch_tags_for_the_second_event() => _notifications[1].SubmittedTags.ToArray().ShouldEqual(["first", "second", "call", "call"]);
    [Fact] void should_send_the_first_events_static_tags_first() => _batchRequest.Events.First().Tags.ToArray().ShouldEqual(["first", "second", "call"]);
    [Fact] void should_send_the_second_events_static_tags_first() => _batchRequest.Events.Last().Tags.ToArray().ShouldEqual(["second", "first", "call"]);
}
