// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_LocalNamespaceCaches;

public class when_a_removal_request_reaches_a_silo
{
    [Theory]
    [InlineData(NamespaceLifecycleStatus.Closing, true)]
    [InlineData(NamespaceLifecycleStatus.Open, true)]
    [InlineData(NamespaceLifecycleStatus.Closing, false)]
    [InlineData(null, true)]
    public async Task should_preserve_readmitted_caches_and_only_acknowledge_its_own_address(NamespaceLifecycleStatus? status, bool onAddressedSilo)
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
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        incarnations.SupportsLifecycle(store).Returns(status.HasValue);
        incarnations.GetStorage(store).Returns(capability);
        if (status is { } lifecycleStatus)
        {
            lifecycles.Get(name).Returns(NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with { Status = lifecycleStatus });
        }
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
            if (status.HasValue) _ = lifecycles.Get(name);
        });
        var forgets = status == NamespaceLifecycleStatus.Open ? 0 : 1;
        await eventStore.Received(forgets).ForgetNamespace(name);
        casing.Received(forgets).Forget(store, name);
        await lifecycles.Received(status.HasValue ? 1 : 0).Get(name);
    }
}
