// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.ExceptionServices;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Storage.Observation;
using IObserver = Cratis.Chronicle.Observation.IObserver;

namespace Cratis.Chronicle.EventSequences;

public partial class EventSequence
{
    static async Task CollectFailure(Func<Task> action, List<Exception> failures)
    {
        try
        {
            await action();
        }
#pragma warning disable CA1031 // The caller throws what is collected.
        catch (Exception exception)
#pragma warning restore CA1031
        {
            failures.Add(exception);
        }
    }

    /// <summary>
    /// Has everything that has read changed events read them again: the observers, and the rehearsals and branches.
    /// </summary>
    /// <param name="eventSourceId">The <see cref="EventSourceId"/> of the changed events.</param>
    /// <param name="affectedEventTypes">The types the events had before they were changed.</param>
    /// <param name="sequenceNumber">The sequence number of the changed event, or null when several were changed.</param>
    /// <returns>Awaitable task.</returns>
    /// <remarks>
    /// The change is already stored and is not made again, so nothing asks later for what is not asked for here. One failure
    /// therefore does not keep the rest from being asked; it is thrown once everything has been.
    /// </remarks>
    /// <exception cref="AggregateException">Thrown when more than one of them failed.</exception>
    async Task RepairAfterContentMutation(EventSourceId eventSourceId, IEnumerable<EventType> affectedEventTypes, EventSequenceNumber? sequenceNumber = null)
    {
        var affected = affectedEventTypes.ToArray();
        List<Exception> failures = [];
        await CollectFailure(() => ReplayForContentMutation(eventSourceId, affected, failures), failures);
        await CollectFailure(() => ReachRehearsalsAndBranches(eventSourceId, affected, sequenceNumber), failures);
        if (failures.Count == 1) ExceptionDispatchInfo.Throw(failures[0]);
        if (failures.Count > 1) throw new AggregateException(failures);
    }

    async Task ReplayForContentMutation(EventSourceId eventSourceId, IEnumerable<EventType> affectedEventTypes, List<Exception> failures)
    {
        var observers = (await ObserverStorage.GetReplayableObserversForEventTypes(affectedEventTypes))
            .DistinctBy(observer => observer.Identifier)
            .ToArray();
        var projectionDefinitions = await GetProjectionDefinitionsForRepair(observers);
        foreach (var observer in observers)
        {
            try
            {
                await ReplayObserverForContentMutation(observer, eventSourceId, projectionDefinitions);
            }
#pragma warning disable CA1031 // The caller throws what is collected.
            catch (Exception exception)
#pragma warning restore CA1031
            {
                logger.FailedReplayingObserverAfterChange(exception, observer.Identifier);
                failures.Add(exception);
            }
        }
    }

    async Task ReplayObserverForContentMutation(ObserverDefinition observer, EventSourceId eventSourceId, IReadOnlyDictionary<string, ProjectionDefinition> projectionDefinitions)
    {
        var key = new ObserverKey(observer.Identifier, _eventSequenceKey.EventStore, _eventSequenceKey.Namespace, _eventSequenceId);
        var grain = GrainFactory.GetGrain<IObserver>(key);

        // A projection or reducer of a rehearsal or branch keeps its own versions of its origin's instances, which a
        // partition replay cannot rebuild: it is rebuilt from the whole event log instead.
        if (BranchScope.IsScoped(_eventSequenceKey.Namespace) && observer.Type is ObserverType.Projection or ObserverType.Reducer)
        {
            await grain.Replay();
            return;
        }

        if (observer.Type == ObserverType.Projection)
        {
            projectionDefinitions.TryGetValue(observer.Identifier.Value, out var definition);
            if (PartitionReplayabilityClassifier.Classify(observer.Type, definition) == PartitionReplayability.Open)
            {
                await grain.Replay();
                return;
            }
        }

        await grain.ReplayPartition(eventSourceId);
    }

    async Task<IReadOnlyDictionary<string, ProjectionDefinition>> GetProjectionDefinitionsForRepair(IEnumerable<ObserverDefinition> observers)
    {
        if (!observers.Any(observer => observer.Type == ObserverType.Projection))
        {
            return new Dictionary<string, ProjectionDefinition>();
        }

        var definitions = await storage.GetEventStore(_eventSequenceKey.EventStore).Projections.GetAll();
        return definitions.ToDictionary(definition => definition.Identifier.Value);
    }
}
