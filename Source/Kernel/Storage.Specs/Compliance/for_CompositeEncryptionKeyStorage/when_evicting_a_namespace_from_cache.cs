// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Storage.Compliance.for_CompositeEncryptionKeyStorage;

public class when_evicting_a_namespace_from_cache
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void should_reach_every_inner_cache_and_warn_only_for_a_cache_that_cannot_evict_a_namespace(bool hasLegacyCache)
    {
        var first = Substitute.For<IEncryptionKeyStorage, IEvictNamespaceEncryptionKeys>();
        var second = Substitute.For<IEncryptionKeyStorage, IEvictNamespaceEncryptionKeys>();
        var other = hasLegacyCache
            ? Substitute.For<IEncryptionKeyStorage, IEvictEncryptionKeyCache>()
            : Substitute.For<IEncryptionKeyStorage>();
        var logger = Substitute.For<ILogger<CompositeEncryptionKeyStorage>>();
        logger.IsEnabled(LogLevel.Warning).Returns(true);
        var composite = new CompositeEncryptionKeyStorage(logger, first, other, second);

        composite.EvictNamespaceFromCache("store", "tenant");

        ((IEvictNamespaceEncryptionKeys)first).Received(1).EvictNamespaceFromCache("store", "tenant");
        ((IEvictNamespaceEncryptionKeys)second).Received(1).EvictNamespaceFromCache("store", "tenant");
        logger.ReceivedCalls().Count(call => call.GetMethodInfo().Name == nameof(ILogger.Log) &&
            (LogLevel)call.GetArguments()[0]! == LogLevel.Warning).ShouldEqual(hasLegacyCache ? 1 : 0);
    }
}
