// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces.for_LocalNamespaceCaches;

public class when_releasing_a_namespace_from_a_store_without_namespace_eviction
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_warn_only_when_the_store_has_a_cache(bool hasCache)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var silo = Substitute.For<ILocalSiloDetails>();
        silo.SiloAddress.Returns(SiloAddress.New(new IPEndPoint(IPAddress.Loopback, 11111), 1));
        var incarnations = Substitute.For<INamespaceIncarnations>();
        incarnations.SupportsLifecycle(store).Returns(true);
        var capability = Substitute.For<IHaveNamespaceIncarnations>();
        var lifecycles = Substitute.For<INamespaceLifecycleStorage>();
        capability.NamespaceLifecycles.Returns(lifecycles);
        incarnations.GetStorage(store).Returns(capability);
        lifecycles.Get(name).Returns(NamespaceLifecycle.Open(name, NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch));
        var keys = hasCache ? Substitute.For<IEncryptionKeyStorage, IEvictEncryptionKeyCache>() : Substitute.For<IEncryptionKeyStorage>();
        var logger = Substitute.For<ILogger<LocalNamespaceCaches>>();
        logger.IsEnabled(LogLevel.Warning).Returns(true);
        var caches = new LocalNamespaceCaches(
            Substitute.For<IStorage>(), incarnations, NamespaceCasingContext.Create(), silo, Substitute.For<INamespaceStateAdmission>(), keys, logger);

        (await caches.Forget(silo.SiloAddress, store, name)).ShouldBeTrue();

        logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log) &&
            (LogLevel)call.GetArguments()[0]! == LogLevel.Warning).ShouldEqual(hasCache ? 1 : 0);
    }
}
