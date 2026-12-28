// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance;

public class when_preserving_and_reading_alternate : given.a_running_inventory
{
    [Fact]
    public async Task should_share_one_inventory_when_the_database_is_already_checked()
    {
        await Marker(EventStoreNamespaceName.Default).CompleteInventory(false);

        await Alternate();

        _inventories.Count.ShouldEqual(2);
    }

    [Fact]
    public async Task should_not_run_more_than_one_inventory_for_each_preserving_caller_when_the_database_is_not_checked()
    {
        // Each read closes the inventory that waits, so nothing is shared here. The reads themselves add none.
        await Alternate();

        _inventories.Count.ShouldEqual(EventStoreCount);
    }

    async Task Alternate()
    {
        var callers = new List<Task> { _running };
        foreach (var store in _stores.Skip(1))
        {
            callers.Add(_provenance.Preserve(store));
            callers.Add(_provenance.EnsureReadable(store, EventStoreNamespaceName.Default, _model));
        }

        _release.SetResult();
        await Finish(callers);
    }
}
