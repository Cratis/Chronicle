// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Projections;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Holds log messages for <see cref="ProjectionsManager"/>.
/// </summary>
internal static partial class ProjectionLogging
{
    [LoggerMessage(LogLevel.Debug, "Setting projection definition and subscribing for projection '{Identifier}'")]
    internal static partial void SettingDefinition(this ILogger<Projection> logger, ProjectionId identifier);

    [LoggerMessage(LogLevel.Warning, "Ignoring projection '{Identifier}' definition from version {IncomingVersion} because version {StoredVersion} is already stored")]
    internal static partial void IgnoringOlderDefinition(this ILogger<Projection> logger, ProjectionId identifier, string incomingVersion, string storedVersion);

    [LoggerMessage(LogLevel.Debug, "Projection '{Identifier}' is a new projection")]
    internal static partial void ProjectionIsNew(this ILogger<Projection> logger, ProjectionId identifier);

    [LoggerMessage(LogLevel.Debug, "Registering projection '{Identifier}' has changed its definition")]
    internal static partial void ProjectionHasChanged(this ILogger<Projection> logger, ProjectionId identifier);

    [LoggerMessage(LogLevel.Information, "Full replay - projection '{Identifier}' in namespace '{Namespace}' changed in a way that may affect existing read models")]
    internal static partial void AutoReplayingProjection(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Partial replay - projection '{Identifier}' in namespace '{Namespace}' only affects {AffectedEventSourceCount} event sources")]
    internal static partial void PartiallyReplayingProjection(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace, int affectedEventSourceCount);

    [LoggerMessage(LogLevel.Information, "No action - projection '{Identifier}' in namespace '{Namespace}' only consumes newly added event types with no historical events")]
    internal static partial void ProjectionEvolutionNeedsNoAction(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Rehydrating projections and pipelines")]
    internal static partial void Rehydrate(this ILogger<Projection> logger);

    [LoggerMessage(LogLevel.Warning, "Projecting for '{Identifier}' in namespace '{Namespace}' failed - discarding its projection engine so the next projection starts from a fresh one")]
    internal static partial void DiscardingFailedProjectionEngine(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Projection '{Identifier}' in namespace '{Namespace}' changed its definition but its observer did not re-subscribe with the new event types in time - recommending a replay instead of replaying automatically")]
    internal static partial void ObserverNeverResubscribed(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Projection '{Identifier}' in namespace '{Namespace}' has a newer definition - not replaying for the superseded change")]
    internal static partial void DefinitionChangeSuperseded(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Information, "Projection '{Identifier}' in namespace '{Namespace}' cannot be replayed for its definition change")]
    internal static partial void DefinitionChangeReplayNotReplayable(this ILogger<Projection> logger, ProjectionId identifier, EventStoreNamespaceName @namespace);

    [LoggerMessage(LogLevel.Warning, "Read model lookup for the replay recommendation for projection '{Identifier}' in event store '{EventStore}', namespace '{Namespace}' timed out - retrying once")]
    internal static partial void RetryingReplayRecommendationReadModelLookup(this ILogger<Projection> logger, ProjectionId identifier, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Error, "Failed to complete the replay recommendation for projection '{Identifier}' in event store '{EventStore}', namespace '{Namespace}'")]
    internal static partial void FailedToCompleteReplayRecommendation(this ILogger<Projection> logger, ProjectionId identifier, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Automatic replay for projection '{Identifier}' in event store '{EventStore}', namespace '{Namespace}' failed - retrying")]
    internal static partial void RetryingReplayAfterFailure(this ILogger<Projection> logger, ProjectionId identifier, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);

    [LoggerMessage(LogLevel.Warning, "Automatic replay for projection '{Identifier}' in event store '{EventStore}', namespace '{Namespace}' kept failing - recommending a replay instead")]
    internal static partial void ReplayFailedRecommending(this ILogger<Projection> logger, ProjectionId identifier, EventStoreName eventStore, EventStoreNamespaceName @namespace, Exception exception);
}
