// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_pending_event_type_has_no_tombstone_flag : given.a_capturer
{
    void Establish()
    {
        var item = new CaptureObservedItem(ItemKey, Item("active").ToJsonString());
        var pending = new CapturePendingCycle(Guid.NewGuid(), null).Create(Baseline, _capture.Declaration, [item]);
        var metadata = pending.Items[0];
        var data = JsonNode.Parse(metadata.Content)!.AsObject();
        data["eventTypes"] = new JsonObject { ["ItemChanged"] = new JsonObject { ["generation"] = 1 } };
        _observations[PendingId] = pending with { Items = [metadata with { Content = data.ToJsonString() }, item] };
        _latestEventTypeGeneration = 2U;
    }

    async Task Because() => await Start();

    [Fact] void should_append_the_latest_generation() => _appends.Single().Events.Single().EventType.Generation.ShouldEqual(_latestEventTypeGeneration);
    [Fact] void should_commit_the_pending_target() => ObservedStatus(Baseline).ShouldEqual("active");
}
