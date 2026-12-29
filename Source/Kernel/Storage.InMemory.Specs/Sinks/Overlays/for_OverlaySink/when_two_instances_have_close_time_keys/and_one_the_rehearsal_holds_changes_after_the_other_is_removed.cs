// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_one_the_rehearsal_holds_changes_after_the_other_is_removed : given.an_overlay_over_close_time_keys
{
    ReadModelInstances _all;
    bool _removedFound;

    async Task Establish()
    {
        await Change(_second, "held");
        await Remove(_first);
    }

    async Task Because()
    {
        await Change(_second, "changed");
        _all = await Page(0, 50);
        _removedFound = await _overlay.FindOrDefault(KeyOf(_first)) is not null;
    }

    [Fact] void should_not_find_the_removed_instance() => _removedFound.ShouldBeFalse();
    [Fact] void should_list_only_the_changed_instance() => TimesIn(_all).ShouldContainOnly((_second, "changed"));
    [Fact] void should_not_count_the_removed_instance() => _all.TotalCount.ShouldEqual(3L);
}
