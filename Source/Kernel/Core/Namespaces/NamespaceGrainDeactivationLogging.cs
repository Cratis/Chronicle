// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class NamespaceGrainDeactivationLogging
{
    [LoggerMessage(LogLevel.Debug, "Deactivating {Count} grains of namespace '{Namespace}' in event store '{EventStore}'")]
    internal static partial void DeactivatingGrains(this ILogger<NamespaceGrainDeactivation> logger, int count, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Failed to request deactivation of grain '{GrainId}'")]
    internal static partial void GrainDeactivationFailed(this ILogger<NamespaceGrainDeactivation> logger, GrainId grainId, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Timed out waiting for {Count} grains of namespace '{Namespace}' in event store '{EventStore}' to deactivate")]
    internal static partial void GrainDeactivationTimedOut(this ILogger<NamespaceGrainDeactivation> logger, int count, EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
