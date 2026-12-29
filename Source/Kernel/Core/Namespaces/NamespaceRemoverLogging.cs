// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Namespaces;

internal static partial class NamespaceRemoverLogging
{
    [LoggerMessage(LogLevel.Information, "Removing namespace '{Namespace}' from event store '{EventStore}'")]
    internal static partial void RemovingNamespace(this ILogger<NamespaceRemover> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Removed namespace '{Namespace}' from event store '{EventStore}'")]
    internal static partial void RemovedNamespace(this ILogger<NamespaceRemover> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "The cache acknowledgement deadline passed for namespace '{Namespace}' in event store '{EventStore}'; continuing removal with a best-effort sweep")]
    internal static partial void NamespaceCacheReleaseDeadline(this ILogger<NamespaceRemover> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Removal of namespace '{Namespace}' in event store '{EventStore}' is waiting for reactor '{Reactor}': its next event sequence number is {NextEventSequenceNumber}, and it must pass {SettleThrough}")]
    internal static partial void WaitingForNamespaceReactor(this ILogger<NamespaceRemover> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, ObserverId reactor, EventSequenceNumber nextEventSequenceNumber, EventSequenceNumber settleThrough);

    [LoggerMessage(LogLevel.Warning, "Failed to remove observer '{ObserverKey}' at step {Step}: {ExceptionType}")]
    internal static partial void ObserverRemovalFailed(this ILogger<NamespaceRemover> logger, ObserverKey observerKey, string step, string exceptionType);

    [LoggerMessage(LogLevel.Debug, "Skipping observer address '{ObserverKey}' that is on another event sequence")]
    internal static partial void SkippingMismatchingObserverAddress(this ILogger<NamespaceRemover> logger, ObserverKey observerKey);

    [LoggerMessage(LogLevel.Warning, "Releasing the grains of namespace '{Namespace}' in event store '{EventStore}' failed")]
    internal static partial void ReleasingGrainsFailed(this ILogger<NamespaceRemover> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Not releasing the grains of namespace '{Namespace}' in event store '{EventStore}': too little of the removal attempt time is left")]
    internal static partial void SkippingGrainRelease(this ILogger<NamespaceRemover> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace);
}
