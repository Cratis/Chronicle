// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_reading;

public class and_the_rehearsal_changed_the_instance : given.an_overlay_over_an_origin
{
    ExpandoObject? _instance;

    async Task Establish()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, Set(initial, "status", "shipped")), WrittenAt);
    }

    async Task Because() => _instance = await _overlay.FindOrDefault(KeyFor("a"));

    [Fact] void should_read_the_rehearsal_version() => ((IDictionary<string, object?>)_instance!)["status"].ShouldEqual("shipped");
    [Fact] void should_leave_the_origin_unchanged() => Row(_origin, "a")!["status"].ShouldEqual("placed");
}
