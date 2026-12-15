// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class the_same_items_in_a_different_order : given.a_capturer
{
    void Establish()
    {
        var first = Item("active");
        var second = new JsonObject { ["id"] = "item-2", ["status"] = "inactive" };
        _observations[_capture.Id] = new CaptureObservation(_capture.Id,
            [new CaptureObservedItem(ItemKey, first.ToJsonString()), new CaptureObservedItem("item-2", second.ToJsonString())]);
        _sourceItems.AddRange([second, first]);
    }

    async Task Because() => await Start();

    [Fact] void should_not_write_a_snapshot() => _observationWrites.ShouldBeEmpty();
    [Fact] void should_not_log_a_failed_cycle() => _cycleErrors.ShouldBeEmpty();
}
