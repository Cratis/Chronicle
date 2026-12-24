// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_one_is_removed : given.an_overlay_over_close_time_keys
{
    IDictionary<TimeOnly, object?> _statuses;
    ExpandoObject? _removed;
    ExpandoObject? _other;

    Task Establish() => Remove(_first);

    async Task Because()
    {
        _statuses = await StatusesInTheOverlay();
        _removed = await _overlay.FindOrDefault(KeyOf(_first));
        _other = await _overlay.FindOrDefault(KeyOf(_second));
    }

    [Fact] void should_list_only_the_other_instance() => _statuses.Keys.ShouldContainOnly(_second);
    [Fact] void should_not_find_the_removed_instance() => _removed.ShouldBeNull();
    [Fact] void should_find_the_other_instance() => _other.ShouldNotBeNull();
}
