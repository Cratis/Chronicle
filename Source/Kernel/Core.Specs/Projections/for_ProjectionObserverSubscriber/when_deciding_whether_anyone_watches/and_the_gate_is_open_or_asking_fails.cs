// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_deciding_whether_anyone_watches;

public class and_the_gate_is_open_or_asking_fails : given.a_page_subscriber
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_notify_without_a_negative_answer(bool gateIsOpen)
    {
        if (gateIsOpen)
        {
            _watchGates.Open(new ProjectionChangesetNotifierKey(_key.ObserverId, _key.EventStore, _key.Namespace));
        }

        _notifier.HasSubscribers().Returns(_ => Task.FromException<bool>(new InvalidOperationException()));
        await _subscriber.OnNext("parent", [_events[0]], new(null));

        await _notifier.Received(gateIsOpen ? 0 : 1).HasSubscribers();
        await _notifier.Received(1).Notify(_key.Namespace, "parent", Arg.Any<JsonObject>(), Arg.Any<ReadModelChangeContext>());
    }
}
