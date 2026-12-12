// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes_in_a_live_rehearsal;

/// <summary>
/// The rehearsal copied order <c language="text">a</c>. Production then renames both customers, which every order joins.
/// </summary>
public class a_copy_of_production_s_event_joining_instances : given.a_live_rehearsal_over_production
{
    async Task Because()
    {
        await Apply("a", RehearsalEvent(4UL, SeededAt), Set(null, "status", "held"));
        await Apply("first", ProductionEvent(5UL, 11UL), Rename("first"));
        await Apply("second", ProductionEvent(6UL, 12UL), Rename("second"));
    }

    [Fact] void should_change_the_joined_instance_the_rehearsal_copied() => Row(_own, "a")!["customerName"].ShouldEqual("renamed first");
    [Fact] void should_keep_the_rehearsal_s_change_of_it() => Row(_own, "a")!["status"].ShouldEqual("held");
    [Fact] void should_not_copy_a_joined_instance_the_rehearsal_reads_through() => Row(_own, "b").ShouldBeNull();
    [Fact] void should_not_create_an_instance_for_the_join_key() => Row(_own, "first").ShouldBeNull();

    static Joined Rename(string customer)
    {
        var initial = new ExpandoObject();
        return new Joined(initial, customer, new PropertyPath("customerId"), ArrayIndexers.NoIndexers, [Set(initial, "customerName", $"renamed {customer}")]);
    }
}
