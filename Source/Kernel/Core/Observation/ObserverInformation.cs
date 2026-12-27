// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using System.Reactive.Subjects;
using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the read model for observer information, providing query access to the observer state and definition stores.
/// </summary>
/// <param name="Id">The unique identifier of the observer.</param>
/// <param name="EventSequenceId">The event sequence the observer is observing.</param>
/// <param name="Type">The type of observer.</param>
/// <param name="Owner">The owner of the observer.</param>
/// <param name="EventTypes">The identifiers of event types the observer is observing.</param>
/// <param name="NextEventSequenceNumber">The next event sequence number the observer will observe.</param>
/// <param name="LastHandledEventSequenceNumber">The event sequence number the observer last handled.</param>
/// <param name="TailEventSequenceNumber">The tail event sequence number of the event sequence.</param>
/// <param name="HandledEventCount">An approximate diagnostic count of events the observer has handled. It can lag or drift, and can over-count after an ambiguous storage acknowledgment. It is not suitable for billing or as proof of exact completion or delivery.</param>
/// <param name="RunningState">The running state of the observer.</param>
/// <param name="IsSubscribed">Whether the observer is subscribed to its handler.</param>
/// <param name="IsReplayable">Whether the observer supports replay scenarios.</param>
[ReadModel]
[BelongsTo(WellKnownServices.Observers)]
public record ObserverInformation(
    string Id,
    string EventSequenceId,
    ObserverType Type,
    ObserverOwner Owner,
    IEnumerable<Contracts.Events.EventType> EventTypes,
    ulong NextEventSequenceNumber,
    ulong LastHandledEventSequenceNumber,
    ulong TailEventSequenceNumber,
    ulong HandledEventCount,
    ObserverRunningState RunningState,
    bool IsSubscribed,
    bool IsReplayable)
{
    /// <summary>
    /// Gets the recorded reason for the observer's quarantine.
    /// </summary>
    public ObserverQuarantineReason QuarantineReason { get; init; }

    /// <summary>
    /// Gets the partitions the observer is replaying, limited to the first 100 in key order.
    /// </summary>
    public IEnumerable<string> ReplayingPartitions { get; init; } = [];

    /// <summary>
    /// Gets the total number of partitions the observer is replaying, including any not listed in <see cref="ReplayingPartitions"/>.
    /// </summary>
    public int ReplayingPartitionCount { get; init; }

    /// <summary>
    /// Gets the partitions waiting to rebuild because their replay job is missing, limited to the first 100 in key order.
    /// </summary>
    public IEnumerable<PartitionWaitingForRebuild> PartitionsWaitingForRebuild { get; init; } = [];

    /// <summary>
    /// Gets the partitions the observer is catching up, limited to the first 100 in key order.
    /// </summary>
    public IEnumerable<string> CatchingUpPartitions { get; init; } = [];

    /// <summary>
    /// Gets the total number of partitions the observer is catching up, including any not listed in <see cref="CatchingUpPartitions"/>.
    /// </summary>
    public int CatchingUpPartitionCount { get; init; }

    /// <summary>
    /// Gets all observers for the given event store and namespace.
    /// </summary>
    /// <param name="eventStore">The name of the event store.</param>
    /// <param name="namespace">The namespace within the event store.</param>
    /// <param name="storage">The <see cref="IStorage"/> to read observers from.</param>
    /// <returns>A collection of observer information.</returns>
    public static async Task<IEnumerable<ObserverInformation>> AllObservers(EventStoreName eventStore, EventStoreNamespaceName @namespace, IStorage storage)
    {
        var definitions = await storage.GetEventStore(eventStore).Observers.GetAll();
        var states = await storage.GetEventStore(eventStore).GetNamespace(@namespace).Observers.GetAll();
        return ObserverInformationConverters.Join(definitions, states);
    }

    /// <summary>
    /// Gets the replayable observers in a namespace that consume any of a set of event types.
    /// </summary>
    /// <param name="eventStore">The name of the event store.</param>
    /// <param name="namespace">The namespace within the event store.</param>
    /// <param name="eventTypes">The identifiers of the event types to find observers for.</param>
    /// <param name="storage">The <see cref="IStorage"/> to read observers from.</param>
    /// <returns>A collection of observer information.</returns>
    /// <remarks>
    /// The join is an inner one on purpose: an observer that has never run has nothing to replay, so unlike the
    /// all-observers listing it must not appear here.
    /// </remarks>
    public static async Task<IEnumerable<ObserverInformation>> GetReplayableObserversForEventTypes(
        EventStoreName eventStore,
        EventStoreNamespaceName @namespace,
        IEnumerable<string> eventTypes,
        IStorage storage)
    {
        var types = eventTypes.Select(eventType => new Concepts.Events.EventType(eventType, Concepts.Events.EventTypeGeneration.First, false));
        var definitions = await storage.GetEventStore(eventStore).Observers.GetReplayableObserversForEventTypes(types);
        var states = await storage.GetEventStore(eventStore).GetNamespace(@namespace).Observers.GetAll();

        return from definition in definitions
               join state in states on definition.Identifier equals state.Identifier
               select ObserverInformationConverters.ToObserverInformation(definition, state);
    }

    /// <summary>
    /// Observes all observers for the given event store and namespace.
    /// </summary>
    /// <param name="eventStore">The name of the event store.</param>
    /// <param name="namespace">The namespace within the event store.</param>
    /// <param name="storage">The <see cref="IStorage"/> to observe observers from.</param>
    /// <returns>An observable subject emitting collections of observer information.</returns>
    public static ISubject<IEnumerable<ObserverInformation>> ObserveObservers(EventStoreName eventStore, EventStoreNamespaceName @namespace, IStorage storage)
    {
        var observable = Observable.Defer(() => storage
            .GetEventStore(eventStore)
            .GetNamespace(@namespace).Observers
            .ObserveAll()
            .CombineLatest(
                storage.GetEventStore(eventStore).Observers.ObserveAll(),
                (states, definitions) => ObserverInformationConverters.Join(definitions, states).ToArray()));
        return Subject.Create<IEnumerable<ObserverInformation>>(
            System.Reactive.Observer.Create<IEnumerable<ObserverInformation>>(_ => { }),
            observable);
    }
}
