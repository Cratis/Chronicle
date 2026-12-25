// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_one_the_rehearsal_holds_is_replaced_after_the_other_is_removed : given.an_overlay_over_close_time_keys
{
    (TimeOnly Time, string? Status)[] _times;
    bool _removedFound;

    async Task Establish()
    {
        await Change(_second, "held");
        await Remove(_first);
    }

    async Task Because()
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["status"] = "replaced";
        await _overlay.ReplaceIsolated(KeyOf(_second), state, WrittenAt + 1);
        _times = await TimesInTheOverlay();
        _removedFound = await _overlay.FindOrDefault(KeyOf(_first)) is not null;
    }

    [Fact] void should_not_find_the_removed_instance() => _removedFound.ShouldBeFalse();
    [Fact] void should_list_only_the_replaced_instance() => _times.ShouldContainOnly((_second, "replaced"));
}
