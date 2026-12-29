// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class many_events_with_static_event_and_call_tags : given.an_event_sequence_with_metadata_and_static_tags
{
    async Task Because() => await _eventSequence.AppendMany(
        [
            new EventForEventSourceId("one", new FirstEvent("one")) { Tags = ["own", "own"] },
            new EventForEventSourceId("two", new SecondEvent("two"))
        ],
        tags: ["call", "call"]);

    [Fact] void should_capture_static_then_event_then_call_tags() => _notifications[0].SubmittedTags.ToArray().ShouldEqual(["first", "own", "own", "call", "call"]);
    [Fact] void should_capture_only_the_second_events_static_and_call_tags() => _notifications[1].SubmittedTags.ToArray().ShouldEqual(["second", "call", "call"]);
    [Fact] void should_send_distinct_tags_in_the_same_order() => _batchRequest.Events.First().Tags.ToArray().ShouldEqual(["first", "own", "call"]);
    [Fact] void should_have_each_events_distinct_tags_on_its_context() => _notifications.Select(_ => string.Join(',', _.Event.Context.Tags.Select(tag => tag.Value))).ToArray().ShouldEqual(["first,own,call", "second,call"]);
}
