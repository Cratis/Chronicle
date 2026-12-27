// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class LocalNamespaceCachesLogging
{
    [LoggerMessage(LogLevel.Warning, "Encryption key store '{StoreType}' cannot evict cached keys for namespace '{Namespace}' in event store '{EventStore}'")]
    internal static partial void NamespaceKeyCacheEvictionUnsupported(this ILogger<LocalNamespaceCaches> logger, Type storeType, EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
