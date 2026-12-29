// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps;

/// <summary>
/// Represents an implementation of <see cref="ICanPerformProjectionPipelineStep"/> that resolves the key for an event.
/// </summary>
/// <param name="eventSequenceStorage"><see cref="IEventSequenceStorage"/> to potentially resolve keys from.</param>
/// <param name="sink"><see cref="ISink"/> for querying the read model.</param>
/// <param name="typeFormats"><see cref="ITypeFormats"/>.</param>
/// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
public class ResolveKey(IEventSequenceStorage eventSequenceStorage, ISink sink, ITypeFormats typeFormats, ILogger<ResolveKey> logger) : ICanPerformProjectionPipelineStep
{
    /// <inheritdoc/>
    public async ValueTask<ProjectionEventContext> Perform(IProjection projection, ProjectionEventContext context)
    {
        logger.ResolvingKey(context.Event.Context.SequenceNumber);
        var keyResolver = projection.GetKeyResolverFor(context.Event.Context.EventType);
        if (!context.TryGetResolvedKey(keyResolver, out var keyResult))
        {
            keyResult = await keyResolver(eventSequenceStorage, sink, context.Event);
            context.MemoizeResolvedKey(keyResolver, keyResult);
        }

        // Handle deferred key resolution - this means the parent wasn't found in Sink yet
        if (keyResult is DeferredKey deferredKey)
        {
            logger.KeyResolutionDeferred(context.Event.Context.SequenceNumber, projection.Identifier, projection.Path);
            QueueDeferredKey(projection, context, deferredKey, logger);
            return context;
        }

        // The resolver has already reported the event type, so skipping the event is not worth another warning
        if (keyResult is EveryEventKeyHasNoValue)
        {
            logger.EveryEventKeyHasNoValue(context.Event.Context.SequenceNumber, projection.Identifier, projection.Path);
            context.MarkEveryEventKeyHasNoValue();
            return context;
        }

        // Handle permanently unresolvable key - all resolution strategies exhausted with no parent found
        if (keyResult is UnusableTemporalKey unusable)
        {
            logger.TemporalKeyUnusable(projection.ReadModel.Identifier, context.EventType.Id, context.EventSequenceNumber, unusable.Property, unusable.SourceType, unusable.TargetType);
            context.MarkTemporalKeyUnusable();
            return context;
        }

        if (keyResult is UnresolvableKey)
        {
            logger.KeyUnresolvable(context.Event.Context.SequenceNumber, projection.Identifier, projection.Path);
            context.MarkKeyUnresolvable();
            return context;
        }

        if (keyResult is not ResolvedKey resolvedKey) return context;
        var key = resolvedKey.Key;
        key = EnsureCorrectTypeForArrayIndexersOnKey(projection, key);

        // An opted-in unmatched join is an ordinary keyed write under the every-event key: without the join flag the
        // existing instance is loaded as initial state, so repeated events under that key accumulate.
        var operationType = resolvedKey.JoinMatch == JoinMatch.UnmatchedWithFallback
            ? context.OperationType & ~ProjectionOperationType.Join
            : context.OperationType;
        return context with { Key = key, JoinKey = resolvedKey.JoinKey ?? key.Value, JoinMatch = resolvedKey.JoinMatch, OperationType = operationType };
    }

    /// <summary>
    /// Queues the deferred event and reports an unusable temporal key only on the first insertion.
    /// </summary>
    /// <param name="projection">The projection for which the key was resolved.</param>
    /// <param name="context">The event context that owns the queue.</param>
    /// <param name="deferredKey">The deferred result.</param>
    /// <param name="logger">The pipeline step logger.</param>
    internal static void QueueDeferredKey(IProjection projection, ProjectionEventContext context, DeferredKey deferredKey, ILogger logger)
    {
        if (context.TryAddDeferredFuture(deferredKey.Future) && deferredKey is DeferredByUnusableTemporalKey temporal)
        {
            var failure = temporal.Unusable;
            logger.TemporalKeyUnusable(projection.ReadModel.Identifier, context.EventType.Id, context.EventSequenceNumber, failure.Property, failure.SourceType, failure.TargetType);
        }
    }

    Key EnsureCorrectTypeForArrayIndexersOnKey(IProjection projection, Key key)
    {
        if (key.ArrayIndexers.IsEmpty)
        {
            return key;
        }

        return key with
        {
            ArrayIndexers = new ArrayIndexers(
                key.ArrayIndexers.All.Select(arrayIndexer =>
                {
                    var targetType = projection.TargetReadModelSchema.GetTargetTypeForPropertyPath(arrayIndexer.ArrayProperty + arrayIndexer.IdentifierProperty, typeFormats);
                    if (targetType is null)
                    {
                        return arrayIndexer;
                    }

                    return arrayIndexer with
                    {
                        Identifier = DecimalValues.ConvertTo(targetType, arrayIndexer.Identifier)
                    };
                }))
        };
    }
}
