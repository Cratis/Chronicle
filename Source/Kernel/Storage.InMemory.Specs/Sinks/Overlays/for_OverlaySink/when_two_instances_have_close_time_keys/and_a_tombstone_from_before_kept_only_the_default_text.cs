// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_a_tombstone_from_before_kept_only_the_default_text : given.an_overlay_over_close_time_keys
{
    IDictionary<TimeOnly, object?> _before;
    IDictionary<TimeOnly, object?> _afterCreatingOneAgain;

    Task Establish() => _tombstoneStorage.Add(BranchSuffix.For(new RehearsalName("Staging")), _container, DefaultText);

    async Task Because()
    {
        _before = await StatusesInTheOverlay();
        await Change(_first, "again");
        _afterCreatingOneAgain = await StatusesInTheOverlay();
    }

    [Fact] void should_keep_hiding_every_instance_it_can_stand_for() => _before.ShouldBeEmpty();
    [Fact] void should_show_only_the_instance_created_again() => _afterCreatingOneAgain.Keys.ShouldContainOnly(_first);
    [Fact] void should_show_what_was_written_to_it() => _afterCreatingOneAgain[_first].ShouldEqual("again");
}
