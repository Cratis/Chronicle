// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class NamespaceCacheReleaseLogging
{
    [LoggerMessage(LogLevel.Warning, "Could not list the active silos to forget caches for namespace '{Namespace}' in event store '{EventStore}'")]
    internal static partial void NamespaceCacheInventoryFailed(this ILogger<NamespaceCacheRelease> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Silo '{Silo}' could not host the target to forget caches for namespace '{Namespace}' in event store '{EventStore}'")]
    internal static partial void NamespaceCacheTargetUnavailable(this ILogger<NamespaceCacheRelease> logger, SiloAddress silo, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Silo '{Silo}' did not acknowledge forgetting caches for namespace '{Namespace}' in event store '{EventStore}'")]
    internal static partial void NamespaceCacheReleaseFailed(this ILogger<NamespaceCacheRelease> logger, SiloAddress silo, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
