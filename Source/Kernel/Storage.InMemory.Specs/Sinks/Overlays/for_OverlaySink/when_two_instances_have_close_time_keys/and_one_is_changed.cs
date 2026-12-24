// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.InMemory.Sinks.Overlays.for_OverlaySink.when_two_instances_have_close_time_keys;

public class and_one_is_changed : given.an_overlay_over_close_time_keys
{
    IDictionary<TimeOnly, object?> _statuses;

    Task Establish() => Change(_first, "shipped");

    async Task Because() => _statuses = await StatusesInTheOverlay();

    [Fact] void should_show_the_changed_instance() => _statuses[_first].ShouldEqual("shipped");
    [Fact] void should_still_show_the_other_instance() => _statuses[_second].ShouldEqual("second");
}
