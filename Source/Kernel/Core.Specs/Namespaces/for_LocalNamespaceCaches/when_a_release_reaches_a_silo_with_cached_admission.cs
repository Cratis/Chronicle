// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Namespaces.for_LocalNamespaceCaches;

public class when_a_release_reaches_a_silo_with_cached_admission : Specification
{
    readonly EventStoreName _store = "store";
    readonly EventStoreNamespaceName _name = "tenant";
    readonly SiloAddress _address = SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1);
    INamespaceStateAdmission _admission;
    LocalNamespaceCaches _caches;
    bool _acknowledged;

    void Establish()
    {
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.SupportsLifecycle(_store).Returns(true);
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        incarnations.GetStorage(_store).Returns(capability);
        lifecycles.Get(_name).Returns(NamespaceLifecycle.Open(_name, NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch));
        var localSilo = Substitute.For<ILocalSiloDetails>();
        localSilo.SiloAddress.Returns(_address);
        _admission = Substitute.For<INamespaceStateAdmission>();
        _caches = new LocalNamespaceCaches(Substitute.For<IStorage>(), incarnations, NamespaceCasingContext.Create(), localSilo, _admission, Substitute.For<IEncryptionKeyStorage>(), NullLogger<LocalNamespaceCaches>.Instance);
    }

    async Task Because() => _acknowledged = await _caches.Forget(_address, _store, _name);

    [Fact] void should_acknowledge_the_release() => _acknowledged.ShouldBeTrue();
    [Fact] void should_evict_the_admission_even_for_an_open_namespace() => _admission.Received(1).Evict(_store, _name);
}
