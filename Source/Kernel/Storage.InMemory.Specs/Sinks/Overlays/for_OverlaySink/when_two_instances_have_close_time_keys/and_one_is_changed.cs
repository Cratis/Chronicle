// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_one_is_changed : given.an_overlay_over_close_time_keys
{
    (TimeOnly Time, string? Status)[] _times;

    Task Establish() => Change(_first, "shipped");

    async Task Because() => _times = await TimesInTheOverlay();

    [Fact] void should_show_the_changed_instance_and_the_other_once_each() => _times.ShouldContainOnly((_first, "shipped"), (_second, "second"));
}
