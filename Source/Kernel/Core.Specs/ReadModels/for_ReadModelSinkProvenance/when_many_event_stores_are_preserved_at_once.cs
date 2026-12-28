// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_many_event_stores_are_preserved_at_once : given.a_running_inventory
{
    async Task Because()
    {
        var waiting = _stores.Skip(1).Select(store => _provenance.Preserve(store)).ToArray();
        _release.SetResult();
        await Finish([_running, .. waiting]);
    }

    [Fact] void should_share_one_inventory_between_the_callers_that_waited() => _inventories.Count.ShouldEqual(2);
}
