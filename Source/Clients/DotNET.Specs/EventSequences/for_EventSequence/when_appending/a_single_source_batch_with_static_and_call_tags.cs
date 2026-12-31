// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class a_single_source_batch_with_static_and_call_tags : given.an_append_with_static_tags
{
    Contracts.Sequences.AppendManyRequest _request;
    AppendedEventWithResult[] _notifications;

    void Establish()
    {
        _subscription = _eventSequence.AppendOperations.Subscribe(events => _notifications = events.ToArray());
        _sequences.When(_ => _.AppendMany(Arg.Any<Contracts.Sequences.AppendManyRequest>(), CallContext.Default))
            .Do(call => _request = call.Arg<Contracts.Sequences.AppendManyRequest>());
    }

    Task Because() => _eventSequence.AppendMany(_eventSourceId, [new TaggedEvent("one"), new TaggedEvent("two")], tags: ["call", "call"]);

    [Fact] void should_send_the_distinct_shared_tags_in_order() => _request.Tags.ToArray().ShouldEqual(["static", "call"]);

    [Fact] void should_notify_for_both_events() => _notifications.Length.ShouldEqual(2);
    [Fact] void should_capture_the_batch_tags_for_the_first_event() => _notifications[0].SubmittedTags.ToArray().ShouldEqual(["static", "call", "call"]);
    [Fact] void should_capture_the_batch_tags_for_the_second_event() => _notifications[1].SubmittedTags.ToArray().ShouldEqual(["static", "call", "call"]);
    [Fact] void should_have_the_distinct_tags_on_each_event_context() => _notifications.Select(_ => string.Join(',', _.Event.Context.Tags.Select(tag => tag.Value))).ToArray().ShouldEqual(["static,call", "static,call"]);
}
