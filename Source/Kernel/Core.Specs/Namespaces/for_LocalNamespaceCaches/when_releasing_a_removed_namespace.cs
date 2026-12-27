// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_LocalNamespaceCaches;

public class when_releasing_a_removed_namespace : Specification
{
    readonly EventStoreName _store = "store";
    readonly EventStoreNamespaceName _name = "tenant";
    readonly SiloAddress _address = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    IEventStoreStorage _eventStore;
    INamespaceStateAdmission _admission;
    IEvictNamespaceEncryptionKeys _keyCache;
    INamespaceCasing _casing;
    LocalNamespaceCaches _caches;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        _eventStore = Substitute.For<IEventStoreStorage, IHaveNamespaceIncarnations>();
        storage.GetEventStore(_store).Returns(_eventStore);
        var capability = (IHaveNamespaceIncarnations)_eventStore;
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        lifecycles.Get(_name).Returns(NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with
        {
            Status = NamespaceLifecycleStatus.Removed
        });
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.SupportsLifecycle(_store).Returns(true);
        incarnations.GetStorage(_store).Returns(capability);
        incarnations.IsAdmitted(_store, _name).Returns(false);
        var localSilo = Substitute.For<ILocalSiloDetails>();
        localSilo.SiloAddress.Returns(_address);
        _admission = Substitute.For<INamespaceStateAdmission>();
        var keys = Substitute.For<IEncryptionKeyStorage, IEvictNamespaceEncryptionKeys>();
        _keyCache = (IEvictNamespaceEncryptionKeys)keys;
        _casing = NamespaceCasingContext.Create();
        _caches = new LocalNamespaceCaches(storage, incarnations, _casing, localSilo, _admission, keys, NullLogger<LocalNamespaceCaches>.Instance);
    }

    async Task Because() => await _caches.Forget(_address, _store, _name);

    [Fact] void should_evict_encryption_keys() => _keyCache.Received(1).EvictNamespaceFromCache(_store, _name);
    [Fact] void should_evict_grain_state_admission() => _admission.Received(1).Evict(_store, _name);
    [Fact] Task should_preserve_storage_handles() => _eventStore.DidNotReceive().ForgetNamespace(_name);
    [Fact] void should_preserve_casing() => _casing.DidNotReceive().Forget(_store, _name);
}
