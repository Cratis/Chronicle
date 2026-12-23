// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSources.for_EventSources;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class with_named_tags_and_a_named_event_source : given.a_scheduled_append
{
    static readonly DateTimeOffset _due = new(2026, 12, 15, 10, 0, 0, TimeSpan.Zero);
    int _callTagEnumerations;

    Task Because()
    {
        var expired = new EventForEventSourceId("vessel-1", "expired")
        {
            EventSource = typeof(ShoppingCartEventSource),
            EventStream = "Items",
            NamedTags = [new NamedTag("region", "north")],
            Tags = ["urgent"]
        };

        return _eventSequence.AppendManyWithSchedules(
            [new EventForEventSourceId("vessel-1", "granted")],
            [new ScheduledEvent("trial:vessel-1", _due, expired)],
            tags: CallTags());
    }

    [Fact]
    void should_send_the_named_tags()
    {
        var tag = _appendRequest.Schedules.Single().Event.NamedTags.Single();
        (tag.Name, tag.Value).ShouldEqual(("region", "north"));
    }

    [Fact] void should_send_the_named_event_source() => _appendRequest.Schedules.Single().Event.EventSource.ShouldEqual("ShoppingCart");
    [Fact] void should_route_to_the_event_source_type_of_the_definition() => _appendRequest.Schedules.Single().Event.EventSourceType.ShouldEqual("ShoppingCart");
    [Fact] void should_route_to_the_named_stream() => _appendRequest.Schedules.Single().Event.EventStreamType.ShouldEqual("Items");
    [Fact] void should_send_the_scheduled_events_own_tags_followed_by_the_same_call_tags() => _appendRequest.Schedules.Single().Event.Tags.ToArray().ShouldEqual(["urgent", "call"]);

    IEnumerable<string> CallTags()
    {
        yield return ++_callTagEnumerations == 1 ? "call" : "different";
    }
}
