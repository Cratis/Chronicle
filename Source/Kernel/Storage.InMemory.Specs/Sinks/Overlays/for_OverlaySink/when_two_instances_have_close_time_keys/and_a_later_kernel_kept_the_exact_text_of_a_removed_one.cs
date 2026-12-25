// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_a_later_kernel_kept_the_exact_text_of_a_removed_one : given.an_overlay_over_close_time_keys
{
    (TimeOnly Time, string? Status)[] _before;
    (TimeOnly Time, string? Status)[] _after;
    bool _removedFound;
    bool _otherFound;
    IReadOnlySet<string> _stored;

    Task Establish() => _tombstoneStorage.Add(_tombstones.Suffix, _container, $"~t1:{_first.Ticks}");

    async Task Because()
    {
        _before = await TimesInTheOverlay();
        _removedFound = await _overlay.FindOrDefault(KeyOf(_first)) is not null;
        _otherFound = await _overlay.FindOrDefault(KeyOf(_second)) is not null;
        await Change(_first, "again");
        _after = await TimesInTheOverlay();
        _stored = await _tombstones.All();
    }

    [Fact] void should_not_find_the_removed_instance() => _removedFound.ShouldBeFalse();
    [Fact] void should_find_the_other_instance() => _otherFound.ShouldBeTrue();
    [Fact] void should_list_only_the_other_instance() => _before.ShouldContainOnly((_second, "second"));
    [Fact] void should_list_both_when_it_is_created_again() => _after.ShouldContainOnly((_first, "again"), (_second, "second"));
    [Fact] void should_forget_the_exact_text_when_it_is_created_again() => _stored.ShouldBeEmpty();
}
