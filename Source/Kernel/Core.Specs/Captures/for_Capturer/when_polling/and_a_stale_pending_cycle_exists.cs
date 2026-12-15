// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_stale_pending_cycle_exists : given.a_capturer
{
    void Establish()
    {
        SeedBaseline("active");
        var oldBaseline = CaptureObservation.Empty(_capture.Id);
        _observations[PendingId] = CapturePendingCycle.Create(
            oldBaseline,
            Guid.NewGuid(),
            _capture.Declaration,
            [new CaptureObservedItem(ItemKey, Item("inactive").ToJsonString())]);
        _sourceItems.Add(Item("active"));
    }

    async Task Because() => await Start();

    [Fact] void should_read_the_source() => _sourceReads.ShouldEqual(1);
    [Fact] void should_not_append_when_the_source_is_unchanged() => _appends.Count.ShouldEqual(0);
    [Fact] void should_clear_the_stale_pending_cycle() => _observations[PendingId].Items.Count.ShouldEqual(0);
    [Fact] void should_not_rewrite_the_baseline() => _observationWrites.Single().ShouldEqual(PendingId);
}
