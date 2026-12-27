// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation.States;

/// <summary>
/// Decides whether a paused replay still fits the event types its client asks for.
/// </summary>
internal static class PausedReplay
{
    /// <summary>
    /// Gets whether a paused replay must be replaced by one that starts from the first event.
    /// </summary>
    /// <param name="paused">The request of the paused replay.</param>
    /// <param name="request">The request a replay would be started with now.</param>
    /// <returns>True if it must be replaced.</returns>
    /// <remarks>
    /// A reducer's read model depends on every event type it is built from, while a reactor only misses something when a type is added.
    /// </remarks>
    internal static bool IsOutdated(ReplayObserverRequest paused, ReplayObserverRequest request)
    {
        var before = ObserverReaderScope.ForRequest(paused.ReaderScope, paused.EventTypes);
        var after = ObserverReaderScope.ForRequest(request.ReaderScope, request.EventTypes);
        var added = Adds(before, paused.EventTypes, after, request.EventTypes);
        return request.ObserverType == ObserverType.Reducer
            ? added || Adds(after, request.EventTypes, before, paused.EventTypes)
            : added;
    }

    static bool Adds(ObserverReaderScope from, IEnumerable<EventType> fromTypes, ObserverReaderScope to, IEnumerable<EventType> toTypes)
    {
        if (from.IsWildcard) return false;
        if (to.IsWildcard) return true;

        var known = fromTypes.Select(_ => (_.Id, _.Generation)).ToHashSet();
        return toTypes.Any(_ => !known.Contains((_.Id, _.Generation)));
    }
}
