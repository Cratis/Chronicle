// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

/// <summary>Resolves event values in key mappings.</summary>
internal static class KeyValueProviders
{
    /// <summary>Resolve an expression against the type of a key property.</summary>
    /// <param name="resolvers">The registered expression resolvers.</param>
    /// <param name="property">The target property.</param>
    /// <param name="expression">The mapped expression.</param>
    /// <returns>The key value provider.</returns>
    internal static ValueProvider<AppendedEvent> ResolveKey(this IEventValueProviderExpressionResolvers resolvers, JsonSchemaProperty property, string expression) =>
        resolvers is EventValueProviderExpressionResolvers typed ? typed.ResolveKey(property, expression) : resolvers.Resolve(property, expression);

    /// <summary>Resolve a mapped identity like a key without putting a key failure in the state.</summary>
    /// <param name="resolvers">The registered expression resolvers.</param>
    /// <param name="property">The target property.</param>
    /// <param name="expression">The mapped expression.</param>
    /// <returns>The mapped identity value provider.</returns>
    internal static ValueProvider<AppendedEvent> ResolveMappedIdentity(this IEventValueProviderExpressionResolvers resolvers, JsonSchemaProperty property, string expression) =>
        resolvers is EventValueProviderExpressionResolvers typed ? typed.ResolveMappedIdentity(property, expression) : resolvers.Resolve(property, expression);

    /// <summary>Identifies targets for which a present value must convert before a key can be built.</summary>
    /// <param name="targetType">The declared key type.</param>
    /// <returns>Whether a present value must convert.</returns>
    internal static bool IsTemporalKeyType(Type? targetType)
    {
        var type = targetType is null ? null : Nullable.GetUnderlyingType(targetType) ?? targetType;
        return type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan);
    }

    /// <summary>Returns a converted temporal key, a permanent failure, or the supplied value for other keys.</summary>
    /// <param name="targetType">The declared key type.</param>
    /// <param name="value">The supplied value, or null for a missing key.</param>
    /// <param name="property">The property supplying the key.</param>
    /// <returns>The converted value or the key failure.</returns>
    internal static object? CheckTemporalKey(Type? targetType, object? value, string property)
    {
        if (value is null || !IsTemporalKeyType(targetType))
        {
            return value;
        }

        return PropertyValueConversion.TryConvert(targetType!, value, out var converted)
            ? converted
            : new UnusableTemporalKey(property, value.GetType().Name, (Nullable.GetUnderlyingType(targetType!) ?? targetType!).Name);
    }
}
