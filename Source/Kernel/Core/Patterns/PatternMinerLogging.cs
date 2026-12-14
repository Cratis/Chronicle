// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Patterns;

internal static partial class PatternMinerLogging
{
    [LoggerMessage(LogLevel.Warning, "Failed persisting behavior patterns for {ScopeCount} scopes in event store {EventStore} in namespace {Namespace} - they stay marked for the next flush")]
    internal static partial void FailedPersistingPatterns(this ILogger<PatternMiner> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, int scopeCount, Exception exception);

    [LoggerMessage(LogLevel.Debug, "Evicted {ScopeCount} behavior pattern scopes in event store {EventStore} in namespace {Namespace}")]
    internal static partial void EvictedScopes(this ILogger<PatternMiner> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, int scopeCount);

    [LoggerMessage(LogLevel.Warning, "Failed persisting a behavior pattern scope for eviction in event store {EventStore} in namespace {Namespace} - it stays resident and marked for the next flush")]
    internal static partial void FailedPersistingScopeForEviction(this ILogger<PatternMiner> logger, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
