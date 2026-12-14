// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Serialization;
using EventType = Cratis.Chronicle.Contracts.Events.EventType;

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// Extension methods for processing <see cref="NestedAttribute"/> and building nested definitions.
/// </summary>
static class NestedDefinitionExtensions
{
    /// <summary>
    /// Processes a <see cref="NestedAttribute"/> on a member and adds the nested definition to the projection definition.
    /// </summary>
    /// <param name="definition">The projection definition to add the nested entry to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="namingPolicy">The naming policy for converting property names.</param>
    /// <param name="memberName">The member name on the projection model.</param>
    /// <param name="memberType">The type of the member (the nullable nested type).</param>
    /// <param name="memberClearWithEventTypes">The event types declared by a member-level <see cref="ClearWithAttribute{TEvent}"/> on the nested member.</param>
    /// <param name="processMember">The action to process child members recursively.</param>
    /// <param name="parentModelType">The type of the parent model that contains this nested property.</param>
    internal static void ProcessNestedAttribute(
        this ProjectionDefinition definition,
        Func<Type, EventType> getOrCreateEventType,
        INamingPolicy namingPolicy,
        string memberName,
        Type memberType,
        IEnumerable<Type> memberClearWithEventTypes,
        Action<MemberInfo, ProjectionDefinition, List<Attribute>, bool, Type?, ChildrenDefinition?> processMember,
        Type? parentModelType = null)
    {
        var nestedType = GetNestedType(memberType);
        if (nestedType is null)
        {
            return;
        }

        var propertyName = (string)ProjectionPropertyPaths.Resolve(memberName, namingPolicy, ProjectionPathRole.Target);

        if (!definition.Nested.TryGetValue(propertyName, out var nestedDef))
        {
            var shouldAutoMap = !Attribute.IsDefined(nestedType, typeof(NoAutoMapAttribute), inherit: true) &&
                               (parentModelType is null || !Attribute.IsDefined(parentModelType, typeof(NoAutoMapAttribute), inherit: true));

            nestedDef = new ChildrenDefinition
            {
                IdentifiedBy = PropertyPath.NotSet,
                From = new Dictionary<EventType, FromDefinition>(),
                Join = new Dictionary<EventType, JoinDefinition>(),
                Children = new Dictionary<string, ChildrenDefinition>(),
                Nested = new Dictionary<string, ChildrenDefinition>(),
                All = new FromEveryDefinition(),
                RemovedWith = new Dictionary<EventType, RemovedWithDefinition>(),
                RemovedWithJoin = new Dictionary<EventType, RemovedWithJoinDefinition>(),
                NoAutoMapProperties = [.. NoAutoMapProperties.CollectFrom(nestedType, namingPolicy)],
                AutoMap = shouldAutoMap ? (Contracts.Projections.AutoMap)AutoMap.Enabled : (Contracts.Projections.AutoMap)AutoMap.Disabled
            };

            definition.Nested[propertyName] = nestedDef;
        }

        AddClearWithEventTypes(memberClearWithEventTypes, nestedDef, getOrCreateEventType);
        ProcessNestedTypeDefinition(nestedType, nestedDef, getOrCreateEventType, namingPolicy, processMember, definition, parentModelType);
    }

    /// <summary>
    /// Processes a <see cref="NestedAttribute"/> on a member within a parent children definition.
    /// </summary>
    /// <param name="parentChildrenDef">The parent children definition to add the nested entry to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="namingPolicy">The naming policy for converting property names.</param>
    /// <param name="memberName">The member name on the projection model.</param>
    /// <param name="memberType">The type of the member (the nullable nested type).</param>
    /// <param name="memberClearWithEventTypes">The event types declared by a member-level <see cref="ClearWithAttribute{TEvent}"/> on the nested member.</param>
    /// <param name="processMember">The action to process child members recursively.</param>
    /// <param name="definition">The root projection definition.</param>
    /// <param name="parentModelType">The type of the parent model that contains this nested property.</param>
    internal static void ProcessNestedAttributeForChildren(
        this ChildrenDefinition parentChildrenDef,
        Func<Type, EventType> getOrCreateEventType,
        INamingPolicy namingPolicy,
        string memberName,
        Type memberType,
        IEnumerable<Type> memberClearWithEventTypes,
        Action<MemberInfo, ProjectionDefinition, List<Attribute>, bool, Type?, ChildrenDefinition?> processMember,
        ProjectionDefinition definition,
        Type? parentModelType = null)
    {
        var nestedType = GetNestedType(memberType);
        if (nestedType is null)
        {
            return;
        }

        var propertyName = (string)ProjectionPropertyPaths.Resolve(memberName, namingPolicy, ProjectionPathRole.Target);

        if (!parentChildrenDef.Nested.TryGetValue(propertyName, out var nestedDef))
        {
            var shouldAutoMap = !Attribute.IsDefined(nestedType, typeof(NoAutoMapAttribute), inherit: true) &&
                               (parentModelType is null || !Attribute.IsDefined(parentModelType, typeof(NoAutoMapAttribute), inherit: true));

            nestedDef = new ChildrenDefinition
            {
                IdentifiedBy = PropertyPath.NotSet,
                From = new Dictionary<EventType, FromDefinition>(),
                Join = new Dictionary<EventType, JoinDefinition>(),
                Children = new Dictionary<string, ChildrenDefinition>(),
                Nested = new Dictionary<string, ChildrenDefinition>(),
                All = new FromEveryDefinition(),
                RemovedWith = new Dictionary<EventType, RemovedWithDefinition>(),
                RemovedWithJoin = new Dictionary<EventType, RemovedWithJoinDefinition>(),
                NoAutoMapProperties = [.. NoAutoMapProperties.CollectFrom(nestedType, namingPolicy)],
                AutoMap = shouldAutoMap ? (Contracts.Projections.AutoMap)AutoMap.Enabled : (Contracts.Projections.AutoMap)AutoMap.Disabled
            };

            parentChildrenDef.Nested[propertyName] = nestedDef;
        }

        AddClearWithEventTypes(memberClearWithEventTypes, nestedDef, getOrCreateEventType);
        ProcessNestedTypeDefinition(nestedType, nestedDef, getOrCreateEventType, namingPolicy, processMember, definition, parentModelType);
    }

    static void ProcessNestedTypeDefinition(
        Type nestedType,
        ChildrenDefinition nestedDef,
        Func<Type, EventType> getOrCreateEventType,
        INamingPolicy namingPolicy,
        Action<MemberInfo, ProjectionDefinition, List<Attribute>, bool, Type?, ChildrenDefinition?> processMember,
        ProjectionDefinition definition,
        Type? parentModelType)
    {
        // Process class-level ClearWith attributes on the nested type
        ProcessClearWithAttributes(nestedType, nestedDef, getOrCreateEventType);

        // Collect class-level FromEvent attributes on the nested type
        var classLevelFromEvents = nestedType.GetCustomAttributes()
            .Where(attr => attr.GetType().IsGenericType &&
                          attr.GetType().GetGenericTypeDefinition() == typeof(FromEventAttribute<>))
            .ToList();

        // Initialize From definitions for class-level FromEvent attributes
        foreach (var attr in classLevelFromEvents)
        {
            var eventType = attr.GetType().GetGenericArguments()[0];
            var eventTypeId = getOrCreateEventType(eventType);
            if (!nestedDef.From.ContainsKey(eventTypeId))
            {
                nestedDef.From[eventTypeId] = new FromDefinition
                {
                    Key = WellKnownExpressions.EventSourceId,
                    UpdateOnly = attr is IFromEventAttribute { UpdateOnly: true },
                    Properties = new Dictionary<string, string>()
                };
            }
        }

        // Process constructor parameters for mapping attributes and [Nested] on record types.
        // Reading directly from parameters (not from auto-generated properties) ensures attributes
        // are found regardless of whether the C# compiler propagates them to properties.
        var primaryConstructor = nestedType.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
            .OrderByDescending(c => c.GetParameters().Length)
            .FirstOrDefault();

        var constructorParamNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (primaryConstructor is not null)
        {
            foreach (var parameter in primaryConstructor.GetParameters())
            {
                constructorParamNames.Add(parameter.Name!);

                var paramPropertyName = (string)ProjectionPropertyPaths.Resolve(parameter.Name!, namingPolicy, ProjectionPathRole.Target);
                var fromEvery = parameter.GetCustomAttribute<FromEveryAttribute>();
                if (fromEvery is not null)
                {
                    ModelBoundProjectionBuilder.AddFromEveryMapping(nestedDef.All, namingPolicy, paramPropertyName, fromEvery);
                }

                foreach (var (setFromAttr, setFromEventType) in parameter.GetAttributesOfGenericType<SetFromAttribute<object>>())
                {
                    var eventPropertyNameProperty = setFromAttr.GetType().GetProperty(nameof(SetFromAttribute<object>.EventPropertyName));
                    var eventPropertyName = eventPropertyNameProperty?.GetValue(setFromAttr) as string;
                    var propertyToUse = eventPropertyName ?? parameter.Name!;
                    nestedDef.From.AddSetMapping(getOrCreateEventType, namingPolicy, setFromEventType, paramPropertyName, propertyToUse, setFromAttr is ISetFromAttribute { SetOnce: true });
                }

                foreach (var (addFromAttr, addFromEventType) in parameter.GetAttributesOfGenericType<AddFromAttribute<object>>())
                {
                    var eventPropertyNameProperty = addFromAttr.GetType().GetProperty(nameof(AddFromAttribute<object>.EventPropertyName));
                    var eventPropertyName = eventPropertyNameProperty?.GetValue(addFromAttr) as string;
                    var propertyToUse = eventPropertyName ?? parameter.Name!;
                    nestedDef.From.AddAddMapping(getOrCreateEventType, namingPolicy, addFromEventType, paramPropertyName, propertyToUse);
                }

                foreach (var (subtractFromAttr, subtractFromEventType) in parameter.GetAttributesOfGenericType<SubtractFromAttribute<object>>())
                {
                    var eventPropertyNameProperty = subtractFromAttr.GetType().GetProperty(nameof(SubtractFromAttribute<object>.EventPropertyName));
                    var eventPropertyName = eventPropertyNameProperty?.GetValue(subtractFromAttr) as string;
                    var propertyToUse = eventPropertyName ?? parameter.Name!;
                    nestedDef.From.AddSubtractMapping(getOrCreateEventType, namingPolicy, subtractFromEventType, paramPropertyName, propertyToUse);
                }

                foreach (var (_, incrementEventType) in parameter.GetAttributesOfGenericType<IncrementAttribute<object>>())
                {
                    nestedDef.From.AddIncrementMapping(getOrCreateEventType, incrementEventType, paramPropertyName);
                }

                foreach (var (_, decrementEventType) in parameter.GetAttributesOfGenericType<DecrementAttribute<object>>())
                {
                    nestedDef.From.AddDecrementMapping(getOrCreateEventType, decrementEventType, paramPropertyName);
                }

                foreach (var (_, countEventType) in parameter.GetAttributesOfGenericType<CountAttribute<object>>())
                {
                    nestedDef.From.AddCountMapping(getOrCreateEventType, countEventType, paramPropertyName);
                }

                var parameterIsNested = parameter.IsDefined(typeof(NestedAttribute), inherit: false);

                // A [ClearWith] on a positional parameter of the nested record is a scalar clear of that member.
                // The parameter, not the generated property, is where the attribute lands, so it has to be read
                // here - the property pass below never sees it.
                if (!parameterIsNested)
                {
                    foreach (var (_, clearWithEventType) in parameter.GetAttributesOfGenericType<ClearWithAttribute<object>>())
                    {
                        ScalarClear.ThrowIfCannotHoldNull(nestedType, parameter);
                        nestedDef.From.AddClearMapping(getOrCreateEventType, clearWithEventType, paramPropertyName);
                    }
                }

                if (parameterIsNested)
                {
                    nestedDef.ProcessNestedAttributeForChildren(
                        getOrCreateEventType,
                        namingPolicy,
                        parameter.Name!,
                        parameter.ParameterType,
                        parameter.GetAttributesOfGenericType<ClearWithAttribute<object>>().Select(_ => _.EventType),
                        processMember,
                        definition,
                        nestedType);
                }
            }
        }

        // Process properties of the nested type for attributes and further [Nested] detection.
        // Properties that correspond to constructor parameters are still processed here because
        // some attributes (e.g. SetValueAttribute) may only appear at the property level.
        foreach (var childProperty in nestedType.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            processMember(childProperty, definition, classLevelFromEvents, false, parentModelType, nestedDef);

            // Check property-level [Nested] only if not already handled as a constructor parameter
            if (!constructorParamNames.Contains(childProperty.Name) &&
                Attribute.IsDefined(childProperty, typeof(NestedAttribute)))
            {
                nestedDef.ProcessNestedAttributeForChildren(
                    getOrCreateEventType,
                    namingPolicy,
                    childProperty.Name,
                    childProperty.PropertyType,
                    childProperty.GetAttributesOfGenericType<ClearWithAttribute<object>>().Select(_ => _.EventType),
                    processMember,
                    definition,
                    nestedType);
            }
        }
    }

    static void ProcessClearWithAttributes(
        Type nestedType,
        ChildrenDefinition nestedDef,
        Func<Type, EventType> getOrCreateEventType) =>
        AddClearWithEventTypes(
            nestedType.GetCustomAttributes()
                .Where(attr => attr.GetType().IsGenericType && attr.GetType().GetGenericTypeDefinition() == typeof(ClearWithAttribute<>))
                .Select(attr => attr.GetType().GetGenericArguments()[0]),
            nestedDef,
            getOrCreateEventType);

    /// <summary>
    /// Registers every event type that clears a nested single-object entry back to null.
    /// </summary>
    /// <param name="eventTypes">The event types that clear the nested object.</param>
    /// <param name="nestedDef">The nested definition to register the clears on.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <remarks>
    /// Both spellings land here: a class-level <see cref="ClearWithAttribute{TEvent}"/> on the nested type, and one
    /// on the member that holds it. They mean the same thing, so they register the same way - the member-level form
    /// exists so the owner can declare the clear without the shared nested type having to know about the event.
    /// </remarks>
    static void AddClearWithEventTypes(
        IEnumerable<Type> eventTypes,
        ChildrenDefinition nestedDef,
        Func<Type, EventType> getOrCreateEventType)
    {
        foreach (var eventType in eventTypes)
        {
            nestedDef.RemovedWith[getOrCreateEventType(eventType)] = new RemovedWithDefinition
            {
                Key = WellKnownExpressions.EventSourceId
            };
        }
    }

    static Type? GetNestedType(Type propertyType)
    {
        // Handle nullable value types and reference types (T? or T)
        if (propertyType.IsGenericType && propertyType.GetGenericTypeDefinition() == typeof(Nullable<>))
        {
            return propertyType.GetGenericArguments()[0];
        }

        // For reference types, return as-is (they're always nullable with nullable reference types)
        if (propertyType.IsClass || propertyType.IsInterface)
        {
            return propertyType;
        }

        return null;
    }
}
