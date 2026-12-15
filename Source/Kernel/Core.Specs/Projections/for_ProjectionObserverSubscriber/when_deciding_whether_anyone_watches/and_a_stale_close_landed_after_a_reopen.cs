// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber.when_deciding_whether_anyone_watches;

public class and_a_stale_close_landed_after_a_reopen : given.a_page_subscriber
{
    void Establish()
    {
        var notifierKey = new ProjectionChangesetNotifierKey(_key.ObserverId, _key.EventStore, _key.Namespace);
        _watchGates.Open(notifierKey);
        _watchGates.Close(notifierKey);
    }

    async Task Because() => await _subscriber.OnNext("parent", [_events[0]], new(null));

    [Fact] void should_confirm_that_someone_is_watching() => _notifier.Received(1).HasSubscribers();
    [Fact] void should_notify_the_watcher() => _notifier.Received(1).Notify(_key.Namespace, "parent", Arg.Any<JsonObject>(), Arg.Any<ReadModelChangeContext>());
}
