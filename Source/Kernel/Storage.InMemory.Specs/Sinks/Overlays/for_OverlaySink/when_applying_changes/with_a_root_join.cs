// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_applying_changes;

public class with_a_root_join : given.an_overlay_over_an_origin
{
    async Task Because()
    {
        // The customer "first" was renamed in the rehearsal: every order joined to it changes, keyed by the customer.
        var initial = new ExpandoObject();
        var join = new Joined(initial, "first", new PropertyPath("customerId"), ArrayIndexers.NoIndexers, [Set(initial, "customerName", "renamed")]);
        await _overlay.ApplyChanges(KeyFor("first"), Changeset(initial, join), WrittenAt);
    }

    [Fact] void should_copy_and_change_the_joined_instance() => Row(_own, "a")!["customerName"].ShouldEqual("renamed");
    [Fact] void should_copy_the_whole_joined_instance() => Row(_own, "a")!["status"].ShouldEqual("placed");
    [Fact] void should_not_copy_instances_the_join_does_not_touch() => Row(_own, "b").ShouldBeNull();
    [Fact] void should_not_create_an_instance_for_the_join_key() => Row(_own, "first").ShouldBeNull();
    [Fact] void should_never_write_to_the_origin() => Row(_origin, "a")!["customerName"].ShouldEqual("first customer");
}
