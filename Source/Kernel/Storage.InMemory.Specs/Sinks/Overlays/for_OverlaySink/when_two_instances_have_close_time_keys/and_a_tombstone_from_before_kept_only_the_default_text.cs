// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Storage.ReadModels;

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_a_tombstone_from_before_kept_only_the_default_text : given.an_overlay_over_close_time_keys
{
    (TimeOnly Time, string? Status)[] _before;
    ReadModelInstances _all;
    List<(TimeOnly Time, string? Status)> _paged;
    IDictionary<string, object?>? _createdAgain;
    ExpandoObject? _other;

    Task Establish() => _tombstoneStorage.Add(_tombstones.Suffix, _container, DefaultText);

    async Task Because()
    {
        _before = await TimesInTheOverlay();
        await Change(_first, "again");
        _all = await Page(0, 50);
        _paged = [];
        for (var skip = 0; skip < 5; skip++)
        {
            _paged.AddRange(TimesIn(await Page(skip, 1)));
        }

        _createdAgain = await _overlay.FindOrDefault(KeyOf(_first));
        _other = await _overlay.FindOrDefault(KeyOf(_second));
    }

    [Fact] void should_hide_every_instance_it_can_stand_for() => _before.ShouldBeEmpty();
    [Fact] void should_list_both_once_when_one_is_created_again() => TimesIn(_all).ShouldContainOnly((_first, "again"), (_second, "second"));
    [Fact] void should_count_both_once() => _all.TotalCount.ShouldEqual(4L);
    [Fact] void should_have_both_on_one_page_each() => _paged.ShouldContainOnly((_first, "again"), (_second, "second"));
    [Fact] void should_find_the_instance_created_again() => _createdAgain!["status"].ShouldEqual("again");
    [Fact] void should_find_the_other_instance() => _other.ShouldNotBeNull();
}
