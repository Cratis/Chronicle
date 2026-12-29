// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Holds log messages for <see cref="KeyResolvers"/>.
/// </summary>
internal static partial class KeyResolversLogMessages
{
    [LoggerMessage(LogLevel.Trace, "Resolving key using key resolver: {KeyResolverName}")]
    internal static partial void ResolvingKey(this ILogger<KeyResolvers> logger, string keyResolverName);

    [LoggerMessage(LogLevel.Warning, "An error occurred while resolving the key resolver: {KeyResolverName}")]
    internal static partial void ErrorResolving(this ILogger<KeyResolvers> logger, string keyResolverName);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: ENTRY - eventType='{EventType}', eventSourceId=[redacted], sequenceNumber={SequenceNumber}")]
    internal static partial void FromParentHierarchyEntry(this ILogger<KeyResolvers> logger, string eventType, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: projection path '{Path}', hasParent={HasParent}, parentKey=[redacted]")]
    internal static partial void FromParentHierarchyStart(this ILogger<KeyResolvers> logger, string path, bool hasParent);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: resolved child key=[redacted], childrenPropertyPath='{ChildrenPropertyPath}', identifiedByProperty='{IdentifiedByProperty}'")]
    internal static partial void FromParentHierarchyChildKey(this ILogger<KeyResolvers> logger, string childrenPropertyPath, string identifiedByProperty);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: parentEventTypeIds count={Count}, eventTypeIds=[{EventTypeIds}]")]
    internal static partial void FromParentHierarchyParentEventTypes(this ILogger<KeyResolvers> logger, int count, string eventTypeIds);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: looking up parent event with parentKey=[redacted] for event types")]
    internal static partial void FromParentHierarchyLookupParentEvent(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: found parent event of type '{EventType}', resolving key using parent's key resolver")]
    internal static partial void FromParentHierarchyFoundParentEvent(this ILogger<KeyResolvers> logger, string eventType);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: parent event lookup returned no event for parentKey=[redacted]")]
    internal static partial void FromParentHierarchyNoParentEventFound(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: looking up root key by sink query with childPropertyPath='{ChildPropertyPath}', parentKey=[redacted]")]
    internal static partial void FromParentHierarchyLookupBySink(this ILogger<KeyResolvers> logger, string childPropertyPath);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: found root key in current state, rootKey=[redacted]")]
    internal static partial void FromParentHierarchyFoundRootKeyInCurrentState(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: found root key by sink query, rootKey=[redacted]")]
    internal static partial void FromParentHierarchyFoundRootKeyBySink(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: creating future for deferred resolution - projection='{Path}', childKey=[redacted]")]
    internal static partial void FromParentHierarchyCreatingFuture(this ILogger<KeyResolvers> logger, string path);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: final result - parentKey=[redacted], arrayIndexers count={ArrayIndexerCount}")]
    internal static partial void FromParentHierarchyResult(this ILogger<KeyResolvers> logger, int arrayIndexerCount);

    [LoggerMessage(LogLevel.Debug, "FromEventValueProviderWithFallbackToEventSourceId: eventValueProvider returned key=[redacted], will use fallback={WillUseFallback}")]
    internal static partial void FromEventValueProviderWithFallback(this ILogger<KeyResolvers> logger, bool willUseFallback);

    [LoggerMessage(LogLevel.Debug, "ResolveParentHierarchyFromSink: starting with currentKey=[redacted], intermediateKeyValue=[redacted], leafChildrenProperty='{LeafChildrenProperty}', leafIdentifiedByProperty='{LeafIdentifiedByProperty}', leafKeyValue=[redacted]")]
    internal static partial void ResolveParentHierarchyFromSinkStart(this ILogger<KeyResolvers> logger, string leafChildrenProperty, string leafIdentifiedByProperty);

    [LoggerMessage(LogLevel.Debug, "ResolveParentHierarchyFromSink: collected {Count} indexers, final result with root key=[redacted]")]
    internal static partial void ResolveParentHierarchyFromSinkResult(this ILogger<KeyResolvers> logger, int count);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: starting with projection path='{Path}', currentKey=[redacted], childKeyValue=[redacted]")]
    internal static partial void CollectParentIndexersStart(this ILogger<KeyResolvers> logger, string path);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: projection hasParent={HasParent}, parent.ChildrenPropertyPath.IsSet={ChildrenPropertyPathIsSet}")]
    internal static partial void CollectParentIndexersProjectionInfo(this ILogger<KeyResolvers> logger, bool hasParent, bool childrenPropertyPathIsSet);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: looking up parent with childPropertyPath='{ChildPropertyPath}', currentKey=[redacted]")]
    internal static partial void CollectParentIndexersLookup(this ILogger<KeyResolvers> logger, string childPropertyPath);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: found root key=[redacted], recursing to collect parent's indexers")]
    internal static partial void CollectParentIndexersFoundRoot(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: no root key found via sink, stopping recursion")]
    internal static partial void CollectParentIndexersNoRootFound(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: adding indexer for childrenProperty='{ChildrenProperty}', identifiedByProperty='{IdentifiedByProperty}', childKeyValue=[redacted]")]
    internal static partial void CollectParentIndexersAddingIndexer(this ILogger<KeyResolvers> logger, string childrenProperty, string identifiedByProperty);

    [LoggerMessage(LogLevel.Debug, "CollectParentIndexers: completed with {Count} indexers collected")]
    internal static partial void CollectParentIndexersCompleted(this ILogger<KeyResolvers> logger, int count);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: found parent event after trying {TriedCount} of {TotalCount} candidate events")]
    internal static partial void FromParentHierarchyFoundParentEventAfterTrying(this ILogger<KeyResolvers> logger, int triedCount, int totalCount);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: skipping deferred parent event at sequence number {SequenceNumber}")]
    internal static partial void FromParentHierarchySkippingDeferredParentEvent(this ILogger<KeyResolvers> logger, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: FindParentEvent START - eventType='{EventType}', eventSourceId=[redacted], parentKey=[redacted]")]
    internal static partial void FromParentHierarchyFindParentEventStart(this ILogger<KeyResolvers> logger, string eventType);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: event type '{EventType}' matches parent type, using current event")]
    internal static partial void FromParentHierarchyEventIsParentType(this ILogger<KeyResolvers> logger, string eventType);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: TryGetLastInstanceOfAny with eventSourceId=[redacted], eventTypes=[{EventTypes}]")]
    internal static partial void FromParentHierarchyTryGetLastInstance(this ILogger<KeyResolvers> logger, string eventTypes);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: TryGetLastInstanceOfAny returned no event")]
    internal static partial void FromParentHierarchyNoEventFoundByTryGetLast(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: TryGetLastInstanceOfAny found event type='{EventType}', sequence={SequenceNumber}")]
    internal static partial void FromParentHierarchyFoundEventByTryGetLast(this ILogger<KeyResolvers> logger, string eventType, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: resolving last event type='{EventType}', sequence={SequenceNumber}")]
    internal static partial void FromParentHierarchyResolvingLastEvent(this ILogger<KeyResolvers> logger, string eventType, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: last event resolved to key=[redacted]")]
    internal static partial void FromParentHierarchyLastEventResolved(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: last event type '{EventType}' not found in parent projection event types")]
    internal static partial void FromParentHierarchyLastEventTypeNotFound(this ILogger<KeyResolvers> logger, string eventType);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: falling back to Sink lookup")]
    internal static partial void FromParentHierarchyFallingBackToSink(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: TryFindByFallback START - parentProjectionPath='{ParentProjectionPath}', parentKey=[redacted]")]
    internal static partial void FromParentHierarchyTryFindByFallbackStart(this ILogger<KeyResolvers> logger, string parentProjectionPath);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: parent projection '{ProjectionPath}' has no IdentifiedByProperty, deferring")]
    internal static partial void FromParentHierarchyNoParentIdentifiedBy(this ILogger<KeyResolvers> logger, string projectionPath);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: querying Sink with childPropertyPath='{ChildPropertyPath}', parentKeyValue=[redacted]")]
    internal static partial void FromParentHierarchySinkQuery(this ILogger<KeyResolvers> logger, string childPropertyPath);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: Sink did NOT find root for childPropertyPath='{ChildPropertyPath}', parentKeyValue=[redacted] - deferring")]
    internal static partial void FromParentHierarchySinkDidNotFindRoot(this ILogger<KeyResolvers> logger, string childPropertyPath);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: parent event not found by parent key, attempting resolution via child's creation event for eventSource=[redacted]")]
    internal static partial void FromParentHierarchyAttemptingViaChildCreationEvent(this ILogger<KeyResolvers> logger);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: resolved key via child's creation event type='{EventType}', key=[redacted]")]
    internal static partial void FromParentHierarchyResolvedViaChildCreationEvent(this ILogger<KeyResolvers> logger, string eventType);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: could not resolve child key [redacted] for projection '{Path}' via a creation event (event type '{EventType}', sequence {SequenceNumber}) — continuing with sink lookup")]
    internal static partial void FromParentHierarchyChildCreationKeyNotResolved(this ILogger<KeyResolvers> logger, string path, string eventType, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Warning, "FromParentHierarchy: all resolution strategies exhausted for child projection '{Path}' with parent key [redacted] — event will be skipped (no future created). This typically indicates a badly-defined projection.")]
    internal static partial void FromParentHierarchyKeyUnresolvable(this ILogger<KeyResolvers> logger, string path);

    [LoggerMessage(LogLevel.Warning, "FromParentHierarchy: child creation event candidate at seq {CreationSeq} is later than the current event at seq {CurrentSeq} — rejecting to prevent an infinite resolution cycle (event store {EventStore}, namespace {Namespace}, projection path {ProjectionPath}, event type {EventType}, attempt {Attempt})")]
    internal static partial void FromParentHierarchyChildCreationEventLaterThanCurrent(this ILogger<KeyResolvers> logger, ulong creationSeq, ulong currentSeq, string eventStore, string @namespace, string? projectionPath, string eventType, string attempt);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: the current event at seq {SequenceNumber} is itself the earliest candidate creation event on its stream — no earlier creation event to anchor to")]
    internal static partial void FromParentHierarchyCurrentEventIsEarliestCreationEvent(this ILogger<KeyResolvers> logger, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "FromParentHierarchy: resolved keyed child update directly from the sink — child key [redacted] found at '{ChildPath}' under root [redacted]")]
    internal static partial void FromParentHierarchyResolvedExistingChildBySink(this ILogger<KeyResolvers> logger, string childPath);
}
