// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_deciding_whether_anyone_watches;

public class and_a_watch_registered_after_the_previous_batch_said_nobody : given.a_page_subscriber
{
    void Establish() => _notifier.HasSubscribers().Returns(false, true);

    async Task Because()
    {
        await _subscriber.OnNext("parent", [_events[0]], new(null));
        await _subscriber.OnNext("child", [_events[1]], new(null));
    }

    [Fact] void should_publish_only_the_watched_change() => _notifier.Received(1).Notify(_key.Namespace, "child", Arg.Any<JsonObject>(), Arg.Any<ReadModelChangeContext>());
    [Fact] void should_not_publish_the_unwatched_change() => _notifier.DidNotReceive().Notify(_key.Namespace, "parent", Arg.Any<JsonObject>(), Arg.Any<ReadModelChangeContext>());
    [Fact] void should_only_serialize_the_watched_change() => _expandoObjectConverter.Received(1).ToJsonObject(Arg.Any<System.Dynamic.ExpandoObject>(), Arg.Any<JsonSchema>());

    [Fact] void should_ask_afresh_after_each_write() => Received.InOrder(() =>
    {
        _cachedPipeline.Handle(Arg.Is<AppendedEvent>(@event => @event == _events[0]));
        _notifier.HasSubscribers();
        _cachedPipeline.Handle(Arg.Is<AppendedEvent>(@event => @event == _events[1]));
        _notifier.HasSubscribers();
    });
}
