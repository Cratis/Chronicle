// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.EventStores;
using Cratis.Chronicle.Contracts.EventTypes;
using Cratis.Chronicle.Contracts.Namespaces;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// The registration contracts shared by all sessions for a generated shape.
/// </summary>
/// <remarks>Definitions and store-level requests are shared; callers must not mutate them.</remarks>
public sealed class ShapeContracts
{
    readonly IList<ProjectionDefinition> _projectionDefinitions;

    ShapeContracts(ShapeCatalog catalog, string eventStore, string sinkTypeId)
    {
        Catalog = catalog;
        EventStore = eventStore;
        var registrations = catalog.EventTypeRegistrations(eventStore).ToList();
        var contractTypes = registrations.ToDictionary(registration => registration.Type.Id, registration => registration.Type, StringComparer.Ordinal);
        var eventTypes = catalog.EventTypes.ToDictionary(type => type.Id, StringComparer.Ordinal);
        var models = catalog.ReadModels.ToDictionary(model => model.Identifier, StringComparer.Ordinal);
        var projections = catalog.Projections.ToDictionary(projection => projection.ReadModel, StringComparer.Ordinal);
        var reducers = catalog.Reducers.ToDictionary(reducer => reducer.ReadModel, StringComparer.Ordinal);

        EnsureEventStore = new() { Name = eventStore };
        EventTypes = new() { EventStore = eventStore, Types = registrations };
        EventSources = new()
        {
            EventStore = eventStore,
            Sources = [.. catalog.EventSourceTypes.Where(group => group.IsExplicit).Select(ShapeContractDefinitions.EventSource)]
        };
        ReadModels = new()
        {
            EventStore = eventStore,
            Owner = ReadModelOwner.Client,
            Source = ReadModelSource.Code,
            ReadModels = [.. catalog.ReadModels.Select(model => ShapeContractDefinitions.ReadModel(
                model, sinkTypeId, projections.GetValueOrDefault(model.Identifier), reducers.GetValueOrDefault(model.Identifier)))]
        };
        Constraints = new() { EventStore = eventStore, Constraints = [.. catalog.Constraints.Select(ShapeContractDefinitions.Constraint)] };
        Projections = [.. catalog.Projections.Select(projection => ShapeContractDefinitions.Projection(projection, models[projection.ReadModel], eventTypes, contractTypes))];
        _projectionDefinitions = Projections;
        Reactors = [.. catalog.Reactors.Select(reactor => ShapeContractDefinitions.Reactor(reactor, contractTypes))];
        Reducers = [.. catalog.Reducers.Select(reducer => ShapeContractDefinitions.Reducer(reducer, contractTypes))];
    }

    /// <summary>
    /// Gets the catalog used to build these contracts.
    /// </summary>
    public ShapeCatalog Catalog { get; }

    /// <summary>
    /// Gets the event store targeted by these contracts.
    /// </summary>
    public string EventStore { get; }

    /// <summary>
    /// Gets the request to ensure the event store exists.
    /// </summary>
    public EnsureEventStoreRequest EnsureEventStore { get; }

    /// <summary>
    /// Gets the event type registration request.
    /// </summary>
    public RegisterEventTypesRequest EventTypes { get; }

    /// <summary>
    /// Gets the explicit event source registration request.
    /// </summary>
    public RegisterEventSourcesRequest EventSources { get; }

    /// <summary>
    /// Gets the read model registration request.
    /// </summary>
    public RegisterManyRequest ReadModels { get; }

    /// <summary>
    /// Gets the constraint registration request.
    /// </summary>
    public RegisterConstraintsRequest Constraints { get; }

    /// <summary>
    /// Gets the projection definitions in catalog order.
    /// </summary>
    public ImmutableArray<ProjectionDefinition> Projections { get; }

    /// <summary>
    /// Gets the reactor definitions in catalog order.
    /// </summary>
    public ImmutableArray<ReactorDefinition> Reactors { get; }

    /// <summary>
    /// Gets the reducer definitions in catalog order.
    /// </summary>
    public ImmutableArray<ReducerDefinition> Reducers { get; }

    /// <summary>
    /// Builds registration contracts from a catalog without sending them.
    /// </summary>
    /// <param name="catalog">The generated workload catalog.</param>
    /// <param name="eventStore">The target event store name.</param>
    /// <param name="sinkTypeId">The read model sink type supported by the target kernel.</param>
    /// <returns>The shared registration contracts.</returns>
    public static ShapeContracts Create(ShapeCatalog catalog, string eventStore, string sinkTypeId) => new(catalog, eventStore, sinkTypeId);

    /// <summary>
    /// Groups registration requests into the waves for one namespace.
    /// </summary>
    /// <param name="namespace">The namespace to ensure and register client observers in.</param>
    /// <param name="connectionId">The client connection identifier.</param>
    /// <param name="registrant">The application registering the full projection set.</param>
    /// <returns>The session, with shared definitions and session-specific request wrappers.</returns>
    public ShapeSession SessionFor(string @namespace, string connectionId, string registrant)
    {
        ImmutableArray<ShapeWave> waves =
        [
            new(ShapeWaveKind.Store, [EnsureEventStore]),
            new(ShapeWaveKind.Namespace, [new EnsureNamespaceRequest { EventStore = EventStore, Namespace = @namespace }]),
            new(ShapeWaveKind.Types, [EventTypes, EventSources]),
            new(ShapeWaveKind.ReadModels, [ReadModels]),
            new(ShapeWaveKind.Observers, ObserverRequests(@namespace, connectionId, registrant))
        ];
        return new(@namespace, connectionId, registrant, waves);
    }

    ImmutableArray<object> ObserverRequests(string @namespace, string connectionId, string registrant) =>
    [
        Constraints,
        new RegisterRequest
        {
            EventStore = EventStore,
            Owner = ProjectionOwner.Client,
            Projections = _projectionDefinitions,
            FullSet = true,
            Registrant = registrant,
            ConnectionId = connectionId,
            Version = null
        },
        .. Reactors.Select(reactor => new RegisterReactor
        {
            ConnectionId = connectionId,
            EventStore = EventStore,
            Namespace = @namespace,
            Reactor = reactor
        }),
        .. Reducers.Select(reducer => new RegisterReducer
        {
            ConnectionId = connectionId,
            EventStore = EventStore,
            Namespace = @namespace,
            Reducer = reducer
        })
    ];
}
