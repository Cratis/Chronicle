// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_pending_target_item_is_malformed : given.a_capturer
{
    void Establish()
    {
        _observations[PendingId] = new CapturePendingCycle(Guid.NewGuid(), []).Create(
            Baseline,
            _capture.Declaration,
            [new CaptureObservedItem(ItemKey, Item("pending").ToJsonString()), new CaptureObservedItem("broken", "{")]);
        _sourceItems.Add(Item("active"));
    }

    async Task Because() => await Start();

    [Fact] void should_append_from_the_fresh_snapshot() => _appends.Single().Events.Single().Content["status"]!.GetValue<string>().ShouldEqual("active");
    [Fact] void should_commit_the_fresh_snapshot() => ObservedStatus(Baseline).ShouldEqual("active");
}
