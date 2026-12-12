// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_reading;

public class and_the_rehearsal_removed_the_instance : given.an_overlay_over_an_origin
{
    ExpandoObject? _instance;
    ExpandoObject? _primary;

    async Task Establish()
    {
        var initial = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(initial, new Removed(initial!)), WrittenAt);
    }

    async Task Because()
    {
        _instance = await _overlay.FindOrDefault(KeyFor("a"));
        _primary = await _overlay.FindInPrimaryOrDefault(KeyFor("a"));
    }

    [Fact] void should_not_read_through_to_the_origin() => _instance.ShouldBeNull();
    [Fact] void should_not_read_through_to_the_origin_in_the_primary_container_either() => _primary.ShouldBeNull();
    [Fact] void should_keep_the_instance_in_the_origin() => Row(_origin, "a").ShouldNotBeNull();
}
