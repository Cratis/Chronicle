// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceIncarnationCoordinator;

public class when_choosing_storage_for_a_recreated_namespace : given.a_coordinator
{
    [Theory]
    [InlineData(true, true, "tenant~#6", 6, "tenant~#6")]
    [InlineData(true, true, null, 4, null)]
    [InlineData(false, true, "tenant~#6", 4, null)]
    [InlineData(true, false, "tenant~#6", 4, null)]
    public async Task should_keep_the_high_water_mark_or_use_the_provider_reservation(
        bool enabled, bool supported, string? reservedName, long generation, string? storageName)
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
        store.ReserveRecreatedNamespaceData(_name, 4).Returns(reservedName is null ? null : new NamespaceDataReservation(reservedName, 6));
        var coordinator = new NamespaceIncarnationCoordinator(_name, _lifecycle, _marker, _effects, _clock, store: store, separateRecreatedNamespaceData: enabled);

        var opened = await coordinator.Ensure(false);

        opened.DataGeneration.ShouldEqual(generation);
        opened.StorageName.ShouldEqual(storageName);
    }
}
