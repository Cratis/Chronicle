// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

/// <summary>
/// The rehearsal copied order <c language="text">a</c>. Production adds a line to it, then discontinues the product
/// line <c language="text">line-1</c>, removing it from every order holding it.
/// </summary>
public class a_copy_of_production_s_event_changing_children : given.a_live_rehearsal_over_production
{
    async Task Because()
    {
        await Apply("a", RehearsalEvent(4UL, SeededAt), Set(null, "status", "held"));
        var line = new ExpandoObject();
        ((IDictionary<string, object?>)line)["lineId"] = "line-2";
        await Apply("a", ProductionEvent(5UL, 11UL), new ChildAdded(line, new PropertyPath("lines"), new PropertyPath("lineId"), "line-2", ArrayIndexers.NoIndexers));
        await Apply("b", ProductionEvent(6UL, 12UL), new ChildRemovedFromAll(new PropertyPath("lines"), new PropertyPath("lineId"), "line-1", ArrayIndexers.NoIndexers));
    }

    [Fact] void should_add_the_child_to_the_copied_instance() => Lines(Row(_own, "a")!).ShouldContain(_ => Equals(_["lineId"], "line-2"));
    [Fact] void should_remove_the_child_from_the_copied_instance() => Lines(Row(_own, "a")!).ShouldNotContain(_ => Equals(_["lineId"], "line-1"));
    [Fact] void should_keep_the_rehearsal_s_change() => Row(_own, "a")!["status"].ShouldEqual("held");
    [Fact] void should_not_copy_the_instance_the_event_was_for() => Row(_own, "b").ShouldBeNull();
}
