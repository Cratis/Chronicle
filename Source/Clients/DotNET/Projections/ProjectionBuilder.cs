// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Linq.Expressions;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Projections.ModelBound;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.ReadModels;
using Cratis.Serialization;
using EventType = Cratis.Chronicle.Contracts.Events.EventType;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Represents a base projection builder.
/// </summary>
/// <param name="namingPolicy">The <see cref="INamingPolicy"/> to use for converting names during serialization.</param>
/// <param name="eventTypes"><see cref="IEventTypes"/> for providing event type information.</param>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> to use for any JSON serialization.</param>
/// <param name="autoMap">AutoMap behavior for properties - defaults to Enabled at top level.</param>
/// <typeparam name="TReadModel">Type of read model to build for.</typeparam>
/// <typeparam name="TBuilder">Type of actual builder.</typeparam>
public class ProjectionBuilder<TReadModel, TBuilder>(
    INamingPolicy namingPolicy,
    IEventTypes eventTypes,
    JsonSerializerOptions jsonSerializerOptions,
    AutoMap autoMap) : IProjectionBuilder<TReadModel, TBuilder>
    where TBuilder : class
{
#pragma warning disable CA1051 // Visible instance fields
#pragma warning disable SA1600 // Elements should be documented
#pragma warning disable SA1629, CA1002, MA0016 // Return abstract
    protected readonly Dictionary<EventType, FromDefinition> _fromDefinitions = [];
    protected readonly Dictionary<PropertyPath, ChildrenDefinition> _childrenDefinitions = [];
    protected readonly Dictionary<PropertyPath, ChildrenDefinition> _nestedDefinitions = [];
    protected readonly Dictionary<EventType, JoinDefinition> _joinDefinitions = [];

    /// <summary>
    /// Holds grouped registrations already expanded into <see cref="_fromDefinitions"/>.
    /// Do not also emit these through <see cref="ProjectionDefinition.FromEvery"/>.
    /// </summary>
    protected readonly List<FromDerivativesDefinition> _fromDerivativesDefinitions = [];

    protected readonly Dictionary<EventType, RemovedWithDefinition> _removedWithDefinitions = [];
    protected readonly Dictionary<EventType, RemovedWithJoinDefinition> _removedWithJoinDefinitions = [];
    protected readonly List<string> _observedEventStores = [];
    protected readonly IReadOnlyList<string> _noAutoMapProperties = NoAutoMapProperties.CollectFrom(typeof(TReadModel), namingPolicy);
    protected FromEveryDefinition _fromEveryDefinition = new();
    protected JsonObject _initialValues = (JsonObject)JsonNode.Parse("{}")!;
    protected AutoMap _autoMap = Attribute.IsDefined(typeof(TReadModel), typeof(NoAutoMapAttribute), inherit: true)
        ? Chronicle.Projections.AutoMap.Disabled
        : autoMap;
    protected ReadModelIdentifier _readModelIdentifier = typeof(TReadModel).GetReadModelIdentifier();

    readonly Dictionary<Events.EventType, FromDefinition> _explicitFromDefinitions = [];
    readonly List<(Type Type, FromDefinition Definition)> _fromRegistrations = [];
    readonly List<Type> _eventTypesToValidate = [];
    readonly List<Action<EventGenerationDelivery>> _buildChildren = [];

    /// <summary>
    /// Gets the registry used by this builder and its child builders.
    /// </summary>
    internal IEventTypes EventTypes => eventTypes;

    internal bool SubscribesToAllEvents { get; private set; }

    internal EventGenerationDelivery GenerationDelivery { get; init; }

    /// <inheritdoc/>
    public TBuilder WithInitialValues(Func<TReadModel> initialValueProviderCallback)
    {
        var instance = initialValueProviderCallback();
        _initialValues = JsonObject.Create(JsonSerializer.SerializeToDocument(instance, jsonSerializerOptions).RootElement)!;
        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public IProjectionBuilder<TReadModel, TBuilder> AutoMap()
    {
        _autoMap = Chronicle.Projections.AutoMap.Enabled;
        return this;
    }

    /// <inheritdoc/>
    public IProjectionBuilder<TReadModel, TBuilder> NoAutoMap()
    {
        _autoMap = Chronicle.Projections.AutoMap.Disabled;
        return this;
    }

    /// <inheritdoc/>
    public TBuilder From<TEvent>(Action<IFromBuilder<TReadModel, TEvent>>? builderCallback = default)
    {
        var type = typeof(TEvent);

        ValidateEventType(type);

        var builder = new FromBuilder<TReadModel, TEvent, TBuilder>(this, namingPolicy);
        builderCallback?.Invoke(builder);
        _fromRegistrations.Add((type, builder.Build()));

        CollectEventStore(type);

        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder Join<TEvent>(Action<IJoinBuilder<TReadModel, TEvent>>? builderCallback = default)
    {
        ValidateEventType(typeof(TEvent));

        var builder = new JoinBuilder<TReadModel, TEvent, TBuilder>(this, namingPolicy);

        builderCallback?.Invoke(builder);
        var eventType = eventTypes.GetEventTypeFor(typeof(TEvent));
        _joinDefinitions[eventType.ToContract()] = builder.Build();
        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder FromEvery(Action<IFromEveryBuilder<TReadModel>> builderCallback)
    {
        var builder = new FromEveryBuilder<TReadModel>(namingPolicy);
        builderCallback(builder);
        var fromEveryDefinition = builder.Build();
        _fromEveryDefinition = new FromEveryDefinition
        {
            Properties = new Dictionary<string, string>(_fromEveryDefinition.Properties.Concat(fromEveryDefinition.Properties)),
            IncludeChildren = fromEveryDefinition.IncludeChildren,
            UnmatchedJoinFallback = _fromEveryDefinition.UnmatchedJoinFallback
        };
        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder FromAll(Action<IFromAllBuilder<TReadModel>> builderCallback)
    {
        var builder = new FromAllBuilder<TReadModel>(namingPolicy);
        builderCallback(builder);
        var fromAllDefinition = builder.Build();
        SubscribesToAllEvents = true;
        _fromEveryDefinition = new FromEveryDefinition
        {
            Properties = new Dictionary<string, string>(_fromEveryDefinition.Properties.Concat(fromAllDefinition.Properties)),
            IncludeChildren = fromAllDefinition.IncludeChildren,
            UnmatchedJoinFallback = _fromEveryDefinition.UnmatchedJoinFallback || fromAllDefinition.UnmatchedJoinFallback
        };
        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder RemovedWith<TEvent>(Action<RemovedWithBuilder<TReadModel, TEvent>>? builderCallback = default)
    {
        var type = typeof(TEvent);

        ValidateEventType(type);

        var removedWithEvent = eventTypes.GetEventTypeFor(typeof(TEvent)).ToContract();
        var removedWithBuilder = new RemovedWithBuilder<TReadModel, TEvent>(namingPolicy);
        builderCallback?.Invoke(removedWithBuilder);
        _removedWithDefinitions[removedWithEvent] = removedWithBuilder.Build();

        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder RemovedWithJoin<TEvent>(Action<RemovedWithJoinBuilder<TReadModel, TEvent>>? builderCallback = default)
    {
        var type = typeof(TEvent);

        ValidateEventType(type);

        var removedWithJoinEvent = eventTypes.GetEventTypeFor(typeof(TEvent)).ToContract();
        var removedWithJoinBuilder = new RemovedWithJoinBuilder<TReadModel, TEvent>(namingPolicy);
        builderCallback?.Invoke(removedWithJoinBuilder);
        _removedWithJoinDefinitions[removedWithJoinEvent] = removedWithJoinBuilder.Build();

        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder Children<TChildModel>(Expression<Func<TReadModel, IEnumerable<TChildModel>>> targetProperty, Action<IChildrenBuilder<TReadModel, TChildModel>> builderCallback)
    {
        var targetPropertyPath = ProjectionPropertyPaths.FromExpression(targetProperty, namingPolicy, ProjectionPathRole.Target, $"the target property on read model '{typeof(TReadModel).FullName}'");
        var builder = new ChildrenBuilder<TReadModel, TChildModel>(namingPolicy, eventTypes, jsonSerializerOptions, Chronicle.Projections.AutoMap.Inherit) { GenerationDelivery = GenerationDelivery };
        builderCallback(builder);
        _buildChildren.Add(delivery => _childrenDefinitions[targetPropertyPath] = builder.Build(delivery));
        return (this as TBuilder)!;
    }

    /// <inheritdoc/>
    public TBuilder Nested<TNestedModel>(Expression<Func<TReadModel, TNestedModel?>> targetProperty, Action<INestedBuilder<TReadModel, TNestedModel>> builderCallback)
    {
        var targetPropertyPath = ProjectionPropertyPaths.FromExpression(targetProperty, namingPolicy, ProjectionPathRole.Target, $"the target property on read model '{typeof(TReadModel).FullName}'");
        var builder = new NestedBuilder<TReadModel, TNestedModel>(namingPolicy, eventTypes, jsonSerializerOptions, Chronicle.Projections.AutoMap.Inherit) { GenerationDelivery = GenerationDelivery };
        builderCallback(builder);
        _buildChildren.Add(delivery => _nestedDefinitions[targetPropertyPath] = builder.Build(delivery));
        return (this as TBuilder)!;
    }

    /// <summary>
    /// Gets the existing contract key for a From registration, comparing event types by value.
    /// </summary>
    /// <param name="eventType">The event type being registered.</param>
    /// <returns>The existing key, or a new contract key if the event has not been registered.</returns>
    protected EventType GetFromEventType(Events.EventType eventType) =>
        _fromDefinitions.Keys.FirstOrDefault(_ => _.ToClient() == eventType) ?? eventType.ToContract();

    /// <summary>
    /// Records the event store an observed event type belongs to, so the event sequence can be inferred.
    /// </summary>
    /// <param name="eventType">The event type being observed.</param>
    protected void CollectEventStore(Type eventType)
    {
        var stores = ProjectionEventTypes.Expand(eventType, eventTypes.AllClrTypes, GenerationDelivery)
            .Select(type => eventTypes.GetDescriptorFor(type, EventStoreName.NotSet).EventStore)
            .OfType<string>();
        _observedEventStores.AddRange(stores.Except(_observedEventStores));
    }

    /// <summary>
    /// Validates a clause's event type using the requested policy, retaining validation for the effective policy.
    /// </summary>
    /// <param name="type">The clause's CLR event type.</param>
    /// <exception cref="TypeIsNotAnEventType">The clause's type is not an event type under the requested policy.</exception>
    protected void ValidateEventType(Type type)
    {
        if (!ProjectionEventTypes.IsEventType(type, eventTypes.AllClrTypes, GenerationDelivery))
        {
            throw new TypeIsNotAnEventType(type);
        }

        _eventTypesToValidate.Add(type);
    }

    /// <summary>
    /// Expands clauses after passive and wildcard declarations have determined the root's effective policy.
    /// </summary>
    /// <param name="generationDelivery">The root projection's effective generation delivery policy.</param>
    /// <exception cref="TypeIsNotAnEventType">A clause's type is not an event type under the effective policy.</exception>
    protected void BuildDefinitions(EventGenerationDelivery generationDelivery)
    {
        foreach (var type in _eventTypesToValidate)
        {
            if (!ProjectionEventTypes.IsEventType(type, eventTypes.AllClrTypes, generationDelivery))
            {
                throw new TypeIsNotAnEventType(type);
            }
        }

        _fromDefinitions.Clear();
        _explicitFromDefinitions.Clear();
        _fromDerivativesDefinitions.Clear();
        foreach (var (type, fromDefinition) in _fromRegistrations)
        {
            var eventTypesInProjection = ProjectionEventTypes.Expand(type, eventTypes.AllClrTypes, generationDelivery).ToArray();

            // Retain inherited mappings separately so a later base registration cannot replace an explicit one.
            // An interface or unregistered base can expand to just one event type and is still inherited.
            if (eventTypesInProjection.Any(_ => _ != type))
            {
                _fromDerivativesDefinitions.Add(new FromDerivativesDefinition
                {
                    EventTypes = eventTypesInProjection.Select(eventTypes.GetEventTypeFor).ToContract(),
                    From = fromDefinition
                });
            }

            foreach (var eventClrType in eventTypesInProjection)
            {
                var eventType = eventTypes.GetEventTypeFor(eventClrType);
                if (eventClrType == type)
                {
                    _explicitFromDefinitions[eventType] = fromDefinition;
                }

                _fromDefinitions[GetFromEventType(eventType)] = BuildFromDefinition(eventType);
            }
        }

        foreach (var buildChild in _buildChildren)
        {
            buildChild(generationDelivery);
        }
    }

    FromDefinition BuildFromDefinition(Events.EventType eventType)
    {
        var inherited = _fromDerivativesDefinitions
            .Where(_ => _.EventTypes.Any(candidate => candidate.ToClient() == eventType))
            .Select(_ => _.From)
            .ToList();
        _explicitFromDefinitions.TryGetValue(eventType, out var explicitDefinition);

        // Match the kernel's routing: an explicit From supplies the key, otherwise the first derivative does.
        var routing = explicitDefinition ?? inherited[0];
        var properties = new Dictionary<string, string>();
        foreach (var definition in inherited)
        {
            foreach (var (property, expression) in definition.Properties)
            {
                properties[property] = expression;
            }
        }

        // Unlike separate kernel subscriptions, one From cannot apply two expressions to the same property.
        // Prefer the explicit mapping regardless of call order, without losing unrelated inherited mappings.
        if (explicitDefinition is not null)
        {
            foreach (var (property, expression) in explicitDefinition.Properties)
            {
                properties[property] = expression;
            }
        }

        return new()
        {
            Key = routing.Key,
            ParentKey = routing.ParentKey,
            UpdateOnly = routing.UpdateOnly,
            Properties = properties
        };
    }
}
