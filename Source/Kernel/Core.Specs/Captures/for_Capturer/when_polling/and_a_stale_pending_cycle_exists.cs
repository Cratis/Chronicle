// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Captures;

namespace Cratis.Chronicle.Captures.for_Capturer.when_polling;

public class and_a_stale_pending_cycle_exists : given.a_capturer
{
    void Establish()
    {
        SeedBaseline("active");
        var oldBaseline = CaptureObservation.Empty(_capture.Id);
        _observations[PendingId] = CapturePendingCycle.Create(
            _capture.Id,
            Guid.NewGuid(),
            CapturePendingCycle.Fingerprint(oldBaseline),
            new Dictionary<string, JsonObject> { [ItemKey] = Item("active") });
        _sourceItems.Add(Item("inactive"));
    }

    async Task Because() => await Start();

    [Fact] void should_read_the_source() => _sourceReads.ShouldEqual(1);
    [Fact] void should_append_the_actual_change() => _appends.Single().Events.Single().Content["status"]!.GetValue<string>().ShouldEqual("inactive");
    [Fact] void should_save_the_current_source_as_the_baseline() => ObservedStatus(Baseline).ShouldEqual("inactive");
}
