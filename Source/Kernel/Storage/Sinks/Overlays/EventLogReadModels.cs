// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.Overlays;

/// <summary>
/// Tells whether a read model is built from the event log only.
/// </summary>
/// <remarks>
/// A branch is a snapshot of its origin's event log, and fork points are positions in it. A read model built from another
/// event sequence - the system sequence, an inbox - carries sequence numbers that cannot be compared with a fork point,
/// so a branch keeps reading such a read model of its origin as it is.
/// </remarks>
public static class EventLogReadModels
{
    /// <summary>
    /// Check whether every projection or reducer producing a read model observes the event log.
    /// </summary>
    /// <param name="eventStore">The <see cref="IEventStoreStorage"/> holding the definitions.</param>
    /// <param name="readModel">The <see cref="ReadModelDefinition"/>.</param>
    /// <returns>True when the read model is built from the event log only; false when no producer is known.</returns>
    public static async Task<bool> IsBuiltFromEventLog(IEventStoreStorage eventStore, ReadModelDefinition readModel)
    {
        switch (readModel.ObserverType)
        {
            case ReadModelObserverType.Projection:
                var projections = (await eventStore.Projections.GetProducersFor(readModel.Identifier, null)).ToArray();
                return projections.Length > 0 && projections.All(projection => projection.EventSequenceId.IsEventLog);

            case ReadModelObserverType.Reducer:
                var reducers = (await eventStore.Reducers.GetAll()).Where(reducer => reducer.ReadModel == readModel.Identifier).ToArray();
                return reducers.Length > 0 && reducers.All(reducer => reducer.EventSequenceId.IsEventLog);

            default:
                return false;
        }
    }
}
