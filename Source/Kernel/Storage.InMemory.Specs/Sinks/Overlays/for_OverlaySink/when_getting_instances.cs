// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink;

public class when_getting_instances : given.an_overlay_over_an_origin
{
    ReadModelInstances _instances;
    IDictionary<string, object?>[] _rows;

    async Task Establish()
    {
        var a = await ReadForWrite("a");
        await _overlay.ApplyChanges(KeyFor("a"), Changeset(a, Set(a, "status", "shipped")), WrittenAt);
        var b = await ReadForWrite("b");
        await _overlay.ApplyChanges(KeyFor("b"), Changeset(b, new Removed(b!)), WrittenAt + 1);
        await _overlay.ApplyChanges(KeyFor("c"), Changeset(new ExpandoObject(), Set(null, "status", "new")), WrittenAt + 2);
    }

    async Task Because()
    {
        _instances = await _overlay.GetInstances(null, 0, 50, ReadModelInstanceVisibility.IncludeUninitialized);
        _rows = [.. _instances.Instances.Cast<IDictionary<string, object?>>()];
    }

    [Fact] void should_show_the_rehearsal_view_of_every_instance() => _rows.Select(row => row["id"]).ShouldEqualInOrder(["a", "c"]);
    [Fact] void should_show_the_rehearsal_version_of_a_changed_instance() => _rows[0]["status"].ShouldEqual("shipped");
    [Fact] void should_count_the_rehearsal_view() => _instances.TotalCount.ShouldEqual(2L);
}
