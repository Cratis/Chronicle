// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable MA0048 // File name must match type name
#pragma warning disable SA1402 // File may only contain a single type

internal static partial class ResolveKeyLogging
{
    [LoggerMessage(LogLevel.Debug, "Resolving key for event with sequence number {SequenceNumber}")]
    internal static partial void ResolvingKey(this ILogger<ResolveKey> logger, ulong sequenceNumber);

    [LoggerMessage(LogLevel.Debug, "Key resolution deferred for event {SequenceNumber} - projection '{ProjectionId}' at path '{Path}' - creating future")]
    internal static partial void KeyResolutionDeferred(this ILogger<ResolveKey> logger, ulong sequenceNumber, string projectionId, string path);

    [LoggerMessage(LogLevel.Debug, "Event {SequenceNumber} has no value for the key declared for every event - projection '{ProjectionId}' at path '{Path}' - event will be skipped")]
    internal static partial void EveryEventKeyHasNoValue(this ILogger<ResolveKey> logger, ulong sequenceNumber, string projectionId, string path);

    [LoggerMessage(LogLevel.Warning, "Key is unresolvable for event {SequenceNumber} - projection '{ProjectionId}' at path '{Path}' - event will be skipped. This typically indicates a badly-defined projection.")]
    internal static partial void KeyUnresolvable(this ILogger<ResolveKey> logger, ulong sequenceNumber, string projectionId, string path);

    [LoggerMessage(LogLevel.Warning, "Skipping event for read model '{ReadModel}', event type '{EventType}' at sequence {SequenceNumber}: key property '{Property}' cannot be converted from {SourceType} to {TargetType}")]
    internal static partial void TemporalKeyUnusable(this ILogger logger, string readModel, string eventType, ulong sequenceNumber, string property, string sourceType, string targetType);
}
