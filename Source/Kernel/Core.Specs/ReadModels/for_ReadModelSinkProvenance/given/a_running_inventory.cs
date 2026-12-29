// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.ReadModels.for_ReadModelSinkProvenance.given;

public class a_running_inventory : a_provenance_inventory
{
    protected const int EventStoreCount = 25;
    protected readonly TaskCompletionSource _release = new(TaskCreationOptions.RunContinuationsAsynchronously);
    protected readonly List<EventStoreName[]> _inventories = [];
    protected EventStoreName[] _stores;
    protected Task _running;

    void Establish()
    {
        _stores = [.. Enumerable.Range(0, EventStoreCount).Select(index => (EventStoreName)$"store-{index}")];
        _storage.GetEventStore(Arg.Any<EventStoreName>()).Returns(_eventStore);
        _storage.GetEventStores().Returns(async _ =>
        {
            var stores = _stores;
            _inventories.Add(stores);
            await _release.Task;
            return (IEnumerable<EventStoreName>)stores;
        });
        _running = _provenance.Preserve(_stores[0]);
    }

    protected static Task Finish(params IEnumerable<Task> callers) => Task.WhenAll(callers).WaitAsync(TimeSpan.FromSeconds(30));
}
