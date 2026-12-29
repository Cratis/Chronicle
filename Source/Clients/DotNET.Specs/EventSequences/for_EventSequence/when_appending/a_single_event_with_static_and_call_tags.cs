// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using ProtoBuf.Grpc;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending;

public class a_single_event_with_static_and_call_tags : given.an_append_with_static_tags
{
    Contracts.Sequences.AppendRequest _request;
    AppendedEventWithResult _notification;

    void Establish()
    {
        _subscription = _eventSequence.AppendOperations.Subscribe(events => _notification = events.Single());
        _sequences.When(_ => _.Append(Arg.Any<Contracts.Sequences.AppendRequest>(), CallContext.Default))
            .Do(call => _request = call.Arg<Contracts.Sequences.AppendRequest>());
    }

    async Task Because()
    {
        string[] tags = ["b", "a", "b"];
        await _eventSequence.Append(_eventSourceId, new TaggedEvent("one"), tags: tags);
        tags[0] = "changed";
    }

    [Fact] void should_capture_static_and_call_tags_in_order_with_duplicates() => _notification.SubmittedTags.ToArray().ShouldEqual(["static", "b", "a", "b"]);
    [Fact] void should_send_distinct_tags_in_order() => _request.Tags.ToArray().ShouldEqual(["static", "b", "a"]);
    [Fact] void should_have_the_distinct_tags_on_the_event_context() => _notification.Event.Context.Tags.Select(_ => _.Value).ToArray().ShouldEqual(["static", "b", "a"]);
}
