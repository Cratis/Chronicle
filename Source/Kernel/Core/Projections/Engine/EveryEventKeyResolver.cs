// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Resolves the key declared for every event, making events without a value for it unresolvable instead of keyed by nothing.
/// </summary>
/// <param name="resolver">The resolver for the declared key.</param>
/// <param name="projection">The projection the key belongs to.</param>
/// <param name="logger">The logger for reporting each skipped event type once.</param>
internal sealed class EveryEventKeyResolver(KeyResolver resolver, IProjection projection, ILogger<ProjectionFactory> logger)
{
    readonly ConcurrentDictionary<EventTypeId, bool> _reportedEventTypes = new();

    /// <summary>
    /// Resolves the key for an event.
    /// </summary>
    /// <param name="eventSequenceStorage">The <see cref="IEventSequenceStorage"/> to resolve from.</param>
    /// <param name="sink">The <see cref="ISink"/> to resolve from.</param>
    /// <param name="event">The <see cref="AppendedEvent"/> to resolve the key for.</param>
    /// <returns>The resolved key, or <see cref="EveryEventKeyHasNoValue"/>.</returns>
    internal async Task<KeyResolverResult> Resolve(IEventSequenceStorage eventSequenceStorage, ISink sink, AppendedEvent @event)
    {
        var result = await resolver(eventSequenceStorage, sink, @event);
        if (result is not ResolvedKey { Key.Value: null })
        {
            return result;
        }

        var eventType = @event.Context.EventType.Id;
        if (_reportedEventTypes.TryAdd(eventType, true))
        {
            logger.EveryEventKeyHasNoValue(projection.Identifier, projection.Path, eventType);
        }

        return new EveryEventKeyHasNoValue();
    }
}
