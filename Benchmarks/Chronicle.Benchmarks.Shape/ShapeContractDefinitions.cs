// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Events.Constraints;
using Cratis.Chronicle.Contracts.EventSources;
using Cratis.Chronicle.Contracts.Observation;
using Cratis.Chronicle.Contracts.Observation.Reactors;
using Cratis.Chronicle.Contracts.Observation.Reducers;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Contracts.ReadModels;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Builds kernel registration definitions in catalog order.
/// </summary>
internal static class ShapeContractDefinitions
{
    const string EventSequence = "event-log";
    const string Key = "$eventSourceId";

    /// <summary>
    /// Builds a read model with a schema and sink for its observer.
    /// </summary>
    /// <param name="model">The read model to register.</param>
    /// <param name="sinkTypeId">The sink type supported by the kernel.</param>
    /// <param name="projection">The projection targeting this read model, if any.</param>
    /// <param name="reducer">The reducer targeting this read model, if any.</param>
    /// <returns>The registration definition.</returns>
    internal static ReadModelDefinition ReadModel(ShapeReadModel model, string sinkTypeId, ShapeProjection? projection, ShapeReducer? reducer) => new()
    {
        Type = new() { Identifier = model.Identifier, Generation = 1 },
        ContainerName = model.Identifier,
        DisplayName = model.Identifier,
        Sink = new() { ConfigurationId = Guid.Empty, TypeId = sinkTypeId, Name = string.Empty },
        Schema = Schema(model, projection),
        Indexes = [],
        ObserverType = reducer is null ? ReadModelObserverType.Projection : ReadModelObserverType.Reducer,
        ObserverIdentifier = projection?.Identifier ?? reducer?.Identifier ?? string.Empty,
        Owner = ReadModelOwner.Client,
        Source = ReadModelSource.Code
    };

    /// <summary>
    /// Maps root, child, and join events into a projection's read model.
    /// </summary>
    /// <param name="projection">The projection to register.</param>
    /// <param name="model">The target read model.</param>
    /// <param name="eventTypes">The catalog event types by identifier.</param>
    /// <param name="contractTypes">The shared contract event types by identifier.</param>
    /// <returns>The registration definition.</returns>
    internal static ProjectionDefinition Projection(
        ShapeProjection projection,
        ShapeReadModel model,
        Dictionary<string, ShapeEventType> eventTypes,
        Dictionary<string, EventType> contractTypes)
    {
        var definition = new ProjectionDefinition
        {
            EventSequenceId = EventSequence,
            Identifier = projection.Identifier,
            ReadModel = projection.ReadModel,
            IsActive = true,
            IsRewindable = true,
            InitialModelState = "{}",
            AutoMap = AutoMap.Disabled,
            From = projection.EventTypeIds.ToDictionary(id => contractTypes[id], id => new FromDefinition
            {
                Key = Key,
                Properties = RootProperties(Math.Min(eventTypes[id].Properties, model.Properties))
            }),
            Join = projection.JoinEventTypeIds.ToDictionary(id => contractTypes[id], _ => new JoinDefinition
            {
                On = "p0",
                Key = Key,
                AutoMap = AutoMap.Disabled,
                Properties = new Dictionary<string, string> { ["joined"] = "p0" }
            })
        };

        if (!projection.ChildEventTypeIds.IsEmpty)
        {
            definition.Children["children"] = new()
            {
                IdentifiedBy = "id",
                AutoMap = AutoMap.Disabled,
                From = projection.ChildEventTypeIds.ToDictionary(id => contractTypes[id], _ => new FromDefinition
                {
                    Key = Key,
                    ParentKey = "p0",
                    Properties = new Dictionary<string, string> { ["p1"] = "p1" }
                })
            };
        }

        return definition;
    }

    /// <summary>
    /// Builds a replayable reactor subscription to the event log.
    /// </summary>
    /// <param name="reactor">The reactor to register.</param>
    /// <param name="contractTypes">The shared contract event types by identifier.</param>
    /// <returns>The registration definition.</returns>
    internal static ReactorDefinition Reactor(ShapeReactor reactor, Dictionary<string, EventType> contractTypes) => new()
    {
        ReactorId = reactor.Identifier,
        EventSequenceId = EventSequence,
        EventTypes = Subscriptions(reactor.EventTypeIds, contractTypes),
        IsReplayable = true
    };

    /// <summary>
    /// Builds an active reducer subscription to the event log.
    /// </summary>
    /// <param name="reducer">The reducer to register.</param>
    /// <param name="contractTypes">The shared contract event types by identifier.</param>
    /// <returns>The registration definition.</returns>
    internal static ReducerDefinition Reducer(ShapeReducer reducer, Dictionary<string, EventType> contractTypes) => new()
    {
        ReducerId = reducer.Identifier,
        EventSequenceId = EventSequence,
        EventTypes = Subscriptions(reducer.EventTypeIds, contractTypes),
        ReadModel = reducer.ReadModel,
        IsActive = true,
        Hash = ShapeIdentifiers.GuidFrom($"{reducer.Identifier}|{string.Join(',', reducer.EventTypeIds)}").ToString("N")
    };

    /// <summary>
    /// Maps a synthetic uniqueness rule to its corresponding contract variant.
    /// </summary>
    /// <param name="constraint">The uniqueness rule to register.</param>
    /// <returns>The registration definition.</returns>
    /// <exception cref="InvalidShapeProfile">The constraint kind is not supported.</exception>
    internal static Constraint Constraint(ShapeConstraint constraint) => constraint.Kind switch
    {
        ShapeConstraintKind.UniqueProperty => new()
        {
            Name = constraint.Name,
            Type = ConstraintType.Unique,
            Definition = new(new UniqueConstraintDefinition
            {
                EventDefinitions = [.. constraint.EventTypeIds.Select(id => new UniqueConstraintEventDefinition
                {
                    EventTypeId = id,
                    Properties = [constraint.Property!]
                })]
            }),
            EventSequences = [EventSequence]
        },
        ShapeConstraintKind.UniqueEventType => new()
        {
            Name = constraint.Name,
            Type = ConstraintType.UniqueEventType,
            Definition = new(new UniqueEventTypeConstraintDefinition { EventTypeIds = [.. constraint.EventTypeIds] })
        },
        _ => throw new InvalidShapeProfile($"Unknown constraint kind '{constraint.Kind}'.")
    };

    /// <summary>
    /// Builds an explicit event source and its stream, when named.
    /// </summary>
    /// <param name="group">The explicit group to register.</param>
    /// <returns>The registration definition.</returns>
    internal static EventSourceDefinition EventSource(ShapeEventSourceType group) => new()
    {
        Name = group.Name,
        Owner = EventSourceOwner.Client,
        Streams = group.StreamType is null ? [] : [new() { Name = group.StreamType }]
    };

    static IList<EventTypeWithKeyExpression> Subscriptions(ImmutableArray<string> ids, Dictionary<string, EventType> contractTypes) =>
        [.. ids.Select(id => new EventTypeWithKeyExpression { EventType = contractTypes[id], Key = Key })];

    static Dictionary<string, string> RootProperties(int count)
    {
        var properties = new Dictionary<string, string>(count, StringComparer.Ordinal);
        for (var index = 0; index < count; index++)
        {
            var name = string.Create(CultureInfo.InvariantCulture, $"p{index}");
            properties.Add(name, name);
        }

        return properties;
    }

    static string Schema(ShapeReadModel model, ShapeProjection? projection)
    {
        var schema = new StringBuilder();
        schema.Append(CultureInfo.InvariantCulture, $"{{\"type\":\"object\",\"title\":\"{model.Identifier}\",\"properties\":{{\"id\":{{\"type\":\"string\"}}");
        for (var index = 0; index < model.Properties; index++)
        {
            schema.Append(CultureInfo.InvariantCulture, $",\"p{index}\":{{\"type\":\"string\"}}");
        }

        if (projection is { JoinEventTypeIds.IsEmpty: false })
        {
            schema.Append(",\"joined\":{\"type\":\"string\"}");
        }

        if (projection is { ChildEventTypeIds.IsEmpty: false })
        {
            schema.Append(",\"children\":{\"type\":\"array\",\"items\":{\"type\":\"object\",\"properties\":{\"id\":{\"type\":\"string\"},\"p1\":{\"type\":\"string\"}}}}");
        }

        return schema.Append("}}").ToString();
    }
}
