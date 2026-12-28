// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_an_event_store_is_added_while_an_inventory_is_running : given.a_running_inventory
{
    static readonly EventStoreName _listed = "listed-later";
    static readonly EventStoreName _unlisted = "not-listed-yet";
    readonly List<EventStoreName> _read = [];

    async Task Because()
    {
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(call =>
        {
            _read.Add(call.Arg<EventStoreName>());
            return _eventStore;
        });
        _stores = [.. _stores, _listed];
        var callers = new[] { _provenance.Preserve(_listed), _provenance.Preserve(_unlisted) };
        _release.SetResult();
        await Finish([_running, .. callers]);
    }

    [Fact] void should_not_have_covered_it_with_the_running_inventory() => _inventories[0].ShouldNotContain(_listed);
    [Fact] void should_run_another_inventory_for_the_callers() => _inventories.Count.ShouldEqual(2);
    [Fact] void should_cover_the_event_store_that_is_listed_now() => _read.ShouldContain(_listed);
    [Fact] void should_cover_the_event_store_that_is_not_listed_yet() => _read.ShouldContain(_unlisted);
}
