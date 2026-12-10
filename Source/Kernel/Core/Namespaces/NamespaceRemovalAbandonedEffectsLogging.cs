// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class NamespaceRemovalAbandonedEffectsLogging
{
    [LoggerMessage(LogLevel.Warning, "Abandoned namespace removal effect completed at stage {Stage} for operation {Operation} in namespace '{Namespace}' in event store '{EventStore}' (faulted: {Faulted})")]
    internal static partial void AbandonedEffectCompleted(
        this ILogger<NamespaceRemovalAbandonedEffects> logger,
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        Guid operation,
        NamespaceRemovalStage stage,
        bool faulted,
        Exception? exception);
}
