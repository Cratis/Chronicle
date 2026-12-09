// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Projections.Engine.Expressions;
using Cratis.Serialization;
using EventType = Cratis.Chronicle.Contracts.Events.EventType;

namespace Cratis.Chronicle.Projections.ModelBound;

/// <summary>
/// Extension methods for working with <see cref="FromDefinition"/>.
/// </summary>
static class FromDefinitionExtensions
{
    /// <summary>
    /// Adds a set mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="namingPolicy">The naming policy for converting property names.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <param name="eventPropertyName">The property name on the event.</param>
    /// <param name="setOnce">Whether the property is only assigned when it has no value yet.</param>
    internal static void AddSetMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, INamingPolicy namingPolicy, Type eventType, string propertyName, string eventPropertyName, bool setOnce = false)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        fromDefinition.Properties[propertyName] = Once((string)ProjectionPropertyPaths.Resolve(eventPropertyName, namingPolicy, ProjectionPathRole.Source), setOnce);
    }

    /// <summary>
    /// Adds an event source identifier mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <param name="setOnce">Whether the property is only assigned when it has no value yet.</param>
    internal static void AddEventSourceIdMapping(this IDictionary<EventType, FromDefinition> targetFrom, EventType eventType, string propertyName, bool setOnce = false)
    {
        targetFrom.GetOrCreateFromDefinition(eventType).Properties[propertyName] = Once(WellKnownExpressions.EventSourceId, setOnce);
    }

    /// <summary>
    /// Adds an add mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="namingPolicy">The naming policy for converting property names.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <param name="eventPropertyName">The property name on the event.</param>
    internal static void AddAddMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, INamingPolicy namingPolicy, Type eventType, string propertyName, string eventPropertyName)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        var convertedEventPropertyName = ProjectionPropertyPaths.Resolve(eventPropertyName, namingPolicy, ProjectionPathRole.Source);
        fromDefinition.Properties[propertyName] = $"{WellKnownExpressions.Add}({convertedEventPropertyName})";
    }

    /// <summary>
    /// Adds a subtract mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="namingPolicy">The naming policy for converting property names.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <param name="eventPropertyName">The property name on the event.</param>
    internal static void AddSubtractMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, INamingPolicy namingPolicy, Type eventType, string propertyName, string eventPropertyName)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        var convertedEventPropertyName = ProjectionPropertyPaths.Resolve(eventPropertyName, namingPolicy, ProjectionPathRole.Source);
        fromDefinition.Properties[propertyName] = $"{WellKnownExpressions.Subtract}({convertedEventPropertyName})";
    }

    /// <summary>
    /// Adds an increment mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    internal static void AddIncrementMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, Type eventType, string propertyName)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        fromDefinition.Properties[propertyName] = WellKnownExpressions.Increment;
    }

    /// <summary>
    /// Adds a decrement mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    internal static void AddDecrementMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, Type eventType, string propertyName)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        fromDefinition.Properties[propertyName] = WellKnownExpressions.Decrement;
    }

    /// <summary>
    /// Adds a count mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    internal static void AddCountMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, Type eventType, string propertyName)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        fromDefinition.Properties[propertyName] = WellKnownExpressions.Count;
    }

    /// <summary>
    /// Adds a set value mapping (constant) to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <param name="invariantValue">The constant value as an invariant string.</param>
    internal static void AddSetValueMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, Type eventType, string propertyName, string invariantValue)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        fromDefinition.Properties[propertyName] = $"{WellKnownExpressions.Value}({invariantValue})";
    }

    /// <summary>
    /// Adds a clear mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="eventType">The event type that clears the member.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <remarks>
    /// A clear is a mapping like any other rather than the absence of one - that is the whole point. The member is
    /// written back to no value every time the event is observed, so the clear survives a full replay instead of
    /// leaving whatever the member last held.
    /// </remarks>
    internal static void AddClearMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, Type eventType, string propertyName)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        fromDefinition.Properties[propertyName] = WellKnownExpressions.Null;
    }

    /// <summary>
    /// Adds a template mapping for the specified event and property.
    /// </summary>
    /// <param name="targetFrom">The from definitions to update.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached event type.</param>
    /// <param name="namingPolicy">The serialization naming policy.</param>
    /// <param name="eventType">The event to map from.</param>
    /// <param name="propertyName">The property to set.</param>
    /// <param name="attribute">The template mapping to apply.</param>
    internal static void AddTemplateMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, INamingPolicy namingPolicy, Type eventType, string propertyName, ISetFromTemplateAttribute attribute)
    {
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(getOrCreateEventType(eventType));
        fromDefinition.Properties[propertyName] = Once(new TemplateExpression(attribute.Template, namingPolicy).Build(), attribute.SetOnce);
    }

    /// <summary>
    /// Adds a context property mapping to the From definition for a given event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary to add the mapping to.</param>
    /// <param name="getOrCreateEventType">Function to get or create a cached EventType instance.</param>
    /// <param name="namingPolicy">The naming policy for converting property names.</param>
    /// <param name="eventType">The event type to map from.</param>
    /// <param name="propertyName">The property name on the projection model.</param>
    /// <param name="contextPropertyName">The property name on the event context.</param>
    /// <param name="setOnce">Whether the property is only assigned when it has no value yet.</param>
    internal static void AddContextPropertyMapping(this IDictionary<EventType, FromDefinition> targetFrom, Func<Type, EventType> getOrCreateEventType, INamingPolicy namingPolicy, Type eventType, string propertyName, string contextPropertyName, bool setOnce = false)
    {
        var eventTypeId = getOrCreateEventType(eventType);
        var fromDefinition = targetFrom.GetOrCreateFromDefinition(eventTypeId);
        var convertedContextPropertyName = ProjectionPropertyPaths.RenderContextPath(contextPropertyName, namingPolicy);
        fromDefinition.Properties[propertyName] = Once($"{WellKnownExpressions.EventContext}({convertedContextPropertyName})", setOnce);
    }

    /// <summary>
    /// Wraps a value expression so it only assigns the property when it has no value yet.
    /// </summary>
    /// <param name="expression">The value expression.</param>
    /// <param name="setOnce">Whether to wrap the expression.</param>
    /// <returns>The expression, wrapped when <paramref name="setOnce"/> is true.</returns>
    internal static string Once(string expression, bool setOnce) =>
        setOnce ? $"{WellKnownExpressions.SetOnce}({expression})" : expression;

    /// <summary>
    /// Converts a CLR value to an invariant string representation suitable for use in projection expressions.
    /// </summary>
    /// <param name="value">The value to convert.</param>
    /// <returns>An invariant string representation of the value.</returns>
    internal static string ConvertValueToInvariantString(object value)
    {
        if (value.GetType().IsEnum)
        {
            return ConvertEnumToInvariantString(value);
        }

        return value switch
        {
            DateTime dateTime => dateTime.ToString("o", CultureInfo.InvariantCulture),
            DateTimeOffset dateTimeOffset => dateTimeOffset.ToString("o", CultureInfo.InvariantCulture),
            DateOnly dateOnly => dateOnly.ToString("o", CultureInfo.InvariantCulture),
            TimeOnly timeOnly => timeOnly.ToString("o", CultureInfo.InvariantCulture),
            IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString()!
        };
    }

    /// <summary>
    /// Gets or creates a FromDefinition for the specified event type.
    /// </summary>
    /// <param name="targetFrom">The target From dictionary.</param>
    /// <param name="eventTypeId">The event type ID.</param>
    /// <returns>The existing or newly created FromDefinition.</returns>
    internal static FromDefinition GetOrCreateFromDefinition(this IDictionary<EventType, FromDefinition> targetFrom, EventType eventTypeId)
    {
        if (!targetFrom.TryGetValue(eventTypeId, out var fromDefinition))
        {
            fromDefinition = new FromDefinition
            {
                Key = WellKnownExpressions.EventSourceId,
                Properties = new Dictionary<string, string>()
            };
            targetFrom[eventTypeId] = fromDefinition;
        }
        return fromDefinition;
    }

    static string ConvertEnumToInvariantString(object value)
    {
        var underlyingType = Enum.GetUnderlyingType(value.GetType());
        return underlyingType == typeof(int)
            ? ((IFormattable)Convert.ChangeType(value, underlyingType)).ToString(null, CultureInfo.InvariantCulture)
            : value.ToString()!;
    }
}
