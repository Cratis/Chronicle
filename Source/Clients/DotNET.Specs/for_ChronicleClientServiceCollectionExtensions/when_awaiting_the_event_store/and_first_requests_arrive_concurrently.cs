// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.for_ChronicleClientServiceCollectionExtensions.when_awaiting_the_event_store;

public class and_first_requests_arrive_concurrently : given.a_host_awaiting_a_cold_event_store
{
    bool _anyOpenCompletedWhileConnecting;
    bool _warmOpenCompletedSynchronously;
    IEventStore[] _stores;
    IEventStore _scopedStore;

    async Task Because()
    {
        using var firstScope = CreateScope("tenant-a", out var firstAccessor);
        using var secondScope = CreateScope("tenant-a", out var secondAccessor);
        using var otherScope = CreateScope("tenant-b", out var otherAccessor);

        var opens = await Task.WhenAll(StartOpen(firstAccessor), StartOpen(secondAccessor), StartOpen(otherAccessor)).WaitAsync(Deadline);
        _anyOpenCompletedWhileConnecting = opens.Any(open => open.IsCompleted);

        _connected.SetResult();
        _stores = await Task.WhenAll(opens).WaitAsync(Deadline);

        using var warmScope = CreateScope("tenant-a", out var warmAccessor);
        var warmOpen = warmAccessor.GetEventStore();
        _warmOpenCompletedSynchronously = warmOpen.IsCompletedSuccessfully;
        _scopedStore = warmScope.ServiceProvider.GetRequiredService<IEventStore>();
    }

    [Fact] void should_return_control_while_connecting() => _anyOpenCompletedWhileConnecting.ShouldBeFalse();
    [Fact] void should_hand_concurrent_requests_the_same_store() => Assert.Same(_stores[0], _stores[1]);
    [Fact] void should_open_each_request_namespace() => _stores.Select(store => store.Namespace.Value).ShouldEqual(["tenant-a", "tenant-a", "tenant-b"]);
    [Fact] void should_resolve_a_warm_store_without_waiting() => _warmOpenCompletedSynchronously.ShouldBeTrue();
    [Fact] void should_resolve_the_scoped_event_store_to_the_same_store() => Assert.Same(_stores[0], _scopedStore);
}
