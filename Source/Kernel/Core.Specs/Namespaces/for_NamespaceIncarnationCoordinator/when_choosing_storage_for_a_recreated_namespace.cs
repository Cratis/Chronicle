// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_choosing_storage_for_a_recreated_namespace : given.a_coordinator
{
    [Theory]
    [InlineData(true, true, false, false, false, 5, "tenant~#5")]
    [InlineData(true, true, true, false, false, 6, "tenant~#6")]
    [InlineData(true, true, false, true, false, 6, "tenant~#6")]
    [InlineData(true, true, false, false, true, 6, "tenant~#6")]
    [InlineData(false, true, false, false, false, 4, null)]
    [InlineData(true, false, false, false, false, 4, null)]
    public async Task should_choose_the_first_free_location_above_the_high_water_mark(
        bool enabled, bool supported, bool listed, bool known, bool hasData, long generation, string? storageName)
    {
        var previous = NamespaceIncarnationId.New();
        _state = NamespaceLifecycle.Open(_name, previous, _clock.GetUtcNow()) with
        {
            Status = NamespaceLifecycleStatus.Removed,
            DataGeneration = 4,
            StorageName = "tenant~#4"
        };
        _markerState = new(previous, false, 0);
        _lifecycle.SeparatesRecreatedData.Returns(supported);
        var store = Substitute.For<IEventStoreStorage>();
        var listing = Substitute.For<INamespaceStorage>();
        store.Namespaces.Returns(listing);
        listing.GetAll().Returns(listed ? [new("Tenant~#5", _clock.GetUtcNow())] : Array.Empty<NamespaceState>());
        var candidate = new EventStoreNamespaceName("tenant~#5");
        if (known) _lifecycle.Get(candidate).Returns(_state with { Namespace = candidate });
        store.NamespaceDataRemains(candidate).Returns(hasData);
        var coordinator = new NamespaceIncarnationCoordinator(_name, _lifecycle, _marker, _effects, _clock, store: store, separateRecreatedNamespaceData: enabled);

        var opened = await coordinator.Ensure(false);

        opened.DataGeneration.ShouldEqual(generation);
        opened.StorageName.ShouldEqual(storageName);
    }
}
