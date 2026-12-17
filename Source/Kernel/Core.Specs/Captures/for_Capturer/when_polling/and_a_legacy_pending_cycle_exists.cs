// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_legacy_pending_cycle_exists : given.a_capturer
{
    void Establish()
    {
        _observations[PendingId] = new CapturePendingCycle(Guid.NewGuid(), null).Create(
            Baseline,
            _capture.Declaration,
            [new CaptureObservedItem(ItemKey, Item("active").ToJsonString())]);
        _latestEventTypeGeneration = 2U;
    }

    async Task Because() => await Start();

    [Fact] void should_append_the_latest_generation() => _appends.Single().Events.Single().EventType.Generation.ShouldEqual(_latestEventTypeGeneration);
    [Fact] void should_commit_the_pending_target() => ObservedStatus(Baseline).ShouldEqual("active");
}
