// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_one_is_removed : given.an_overlay_over_close_time_keys
{
    (TimeOnly Time, string? Status)[] _times;
    ExpandoObject? _removed;
    ExpandoObject? _other;
    IReadOnlySet<string> _stored;

    Task Establish() => Remove(_first);

    async Task Because()
    {
        _times = await TimesInTheOverlay();
        _removed = await _overlay.FindOrDefault(KeyOf(_first));
        _other = await _overlay.FindOrDefault(KeyOf(_second));
        _stored = await _tombstones.All();
    }

    [Fact] void should_store_only_the_text_earlier_kernels_look_for() => _stored.ShouldContainOnly(DefaultText);
    [Fact] void should_not_find_the_removed_instance() => _removed.ShouldBeNull();
    [Fact] void should_not_find_the_other_instance_sharing_the_text() => _other.ShouldBeNull();
    [Fact] void should_list_neither() => _times.ShouldBeEmpty();
}
