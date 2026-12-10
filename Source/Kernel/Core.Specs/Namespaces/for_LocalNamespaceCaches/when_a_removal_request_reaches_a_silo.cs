// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Namespaces.for_LocalNamespaceCaches;

public class when_a_removal_request_reaches_a_silo
{
    [Theory]
    [InlineData(false, true)]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task should_preserve_readmitted_caches_and_only_acknowledge_its_own_address(bool admitted, bool onAddressedSilo)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var addressedSilo = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
        var localSilo = Substitute.For<ILocalSiloDetails>();
        localSilo.SiloAddress.Returns(onAddressedSilo ? addressedSilo : SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11112), 2));
        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        storage.GetEventStore(store).Returns(eventStore);
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.SupportsLifecycle(store).Returns(true);
        incarnations.IsAdmitted(store, name).Returns(admitted);
        var casing = NamespaceCasingContext.Create();
        var caches = new LocalNamespaceCaches(storage, incarnations, casing, localSilo);

        var acknowledged = await caches.Forget(addressedSilo, store, name);

        acknowledged.ShouldEqual(onAddressedSilo);
        await eventStore.Received(admitted ? 0 : 1).ForgetNamespace(name);
        casing.Received(admitted ? 0 : 1).Forget(store, name);
    }
}
