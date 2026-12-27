// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_LocalNamespaceCaches;

public class when_a_removal_request_reaches_a_silo
{
    [Theory]
    [InlineData(true, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public async Task should_preserve_readmitted_caches_and_only_acknowledge_its_own_address(bool supportsLifecycle, bool admitted, bool onAddressedSilo)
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
        incarnations.SupportsLifecycle(store).Returns(supportsLifecycle);
        incarnations.IsAdmitted(store, name).Returns(admitted);
        var casing = NamespaceCasingContext.Create();
        var admission = Substitute.For<INamespaceStateAdmission>();
        var keys = Substitute.For<IEncryptionKeyStorage, IEvictNamespaceEncryptionKeys>();
        var keyCache = (IEvictNamespaceEncryptionKeys)keys;
        var caches = new LocalNamespaceCaches(storage, incarnations, casing, localSilo, admission, keys, NullLogger<LocalNamespaceCaches>.Instance);

        var acknowledged = await caches.Forget(addressedSilo, store, name);

        acknowledged.ShouldEqual(onAddressedSilo);
        keyCache.Received(1).EvictNamespaceFromCache(store, name);
        Received.InOrder(() =>
        {
            admission.Evict(store, name);
            keyCache.EvictNamespaceFromCache(store, name);
            if (supportsLifecycle) _ = incarnations.IsAdmitted(store, name);
        });
        var forgets = !supportsLifecycle || !admitted ? 1 : 0;
        await eventStore.Received(forgets).ForgetNamespace(name);
        casing.Received(forgets).Forget(store, name);
        if (!supportsLifecycle) await incarnations.DidNotReceive().IsAdmitted(store, name);
    }
}
