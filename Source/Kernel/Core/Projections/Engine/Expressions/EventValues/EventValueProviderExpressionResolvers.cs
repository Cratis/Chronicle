// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Reflection;
using Cratis.Types;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Projections.Engine.Expressions.EventValues;

/// <summary>
/// Represents an implementation of <see cref="IReadModelPropertyExpressionResolvers"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="ITypeFormats"/> class.
/// </remarks>
/// <param name="typeFormats"><see cref="ITypeFormats"/> for finding target types.</param>
/// <param name="logger"><see cref="ILogger{T}"/> for logging.</param>
public partial class EventValueProviderExpressionResolvers(ITypeFormats typeFormats, ILogger<EventValueProviderExpressionResolvers> logger) : IEventValueProviderExpressionResolvers
{
    static readonly IEventValueProviderExpressionResolver[] _innerResolvers =
    [
        new EventSourceIdExpressionResolver(),
        new NullExpressionResolver(),
        new EventContextPropertyExpressionResolver(),
        new CausedByExpressionResolver(),
        new LiteralExpressionResolver(),
        new EventContentExpressionResolver(),
        new ValueExpressionResolver()
    ];

    static readonly TemplateExpressionResolver _templateResolver = new(_innerResolvers);
    static readonly IEventValueProviderExpressionResolver[] _resolvers = [_templateResolver, .. _innerResolvers];

    /// <inheritdoc/>
    public bool CanResolve(string expression) => TemplateExpression.IsTemplate(expression)
        ? _templateResolver.CanResolve(expression)
        : _resolvers.Any(_ => _.CanResolve(expression));

    /// <inheritdoc/>
    public ValueProvider<AppendedEvent> Resolve(JsonSchemaProperty targetSchemaProperty, string expression)
    {
        return Resolve(targetSchemaProperty, expression, isKey: false);
    }

    /// <summary>
    /// Resolves an expression for a key property.
    /// </summary>
    /// <param name="targetSchemaProperty">The schema of the target property.</param>
    /// <param name="expression">The mapped expression.</param>
    /// <returns>The value provider.</returns>
    internal ValueProvider<AppendedEvent> ResolveKey(JsonSchemaProperty targetSchemaProperty, string expression) =>
        Resolve(targetSchemaProperty, expression, isKey: true);

    /// <summary>
    /// Resolves an expression for a mapped identity, falling back to the conversion used for other properties.
    /// </summary>
    /// <param name="targetSchemaProperty">The schema of the target property.</param>
    /// <param name="expression">The mapped expression.</param>
    /// <returns>The value provider.</returns>
    internal ValueProvider<AppendedEvent> ResolveMappedIdentity(JsonSchemaProperty targetSchemaProperty, string expression) =>
        Resolve(targetSchemaProperty, expression, isKey: true, fallBackToPropertyConversion: true);

    /// <summary>
    /// Gets the type a property is converted to.
    /// </summary>
    /// <param name="property">The schema of the property.</param>
    /// <returns>The type, or null when the schema does not declare one.</returns>
    internal Type? TargetTypeFor(JsonSchemaProperty property) => property.GetTargetTypeForJsonSchemaProperty(typeFormats);

    static bool TryGetWrappedScalarValue(IDictionary<string, object> input, JsonSchemaProperty schemaProperty, ITypeFormats typeFormats, out object? value)
    {
        value = null;
        return input.Count == 1 &&
            input.TryGetValue("value", out value) &&
            schemaProperty.GetTargetTypeForJsonSchemaProperty(typeFormats) is not null;
    }

    /// <summary>
    /// Dictionaries are values to preserve, not sequences of key/value pairs to project as arrays.
    /// </summary>
    /// <param name="input">The input value.</param>
    /// <param name="inputType">The type of the input value.</param>
    /// <returns><see langword="true"/> if the input is a dictionary; otherwise <see langword="false"/>.</returns>
    static bool IsDictionary(object input, Type inputType) =>
        input is IDictionary ||
        inputType.IsDictionary() ||
        inputType.GetInterfaces().Any(_ => _.IsGenericType && _.GetGenericTypeDefinition() == typeof(IReadOnlyDictionary<,>));

    static IDictionary<string, object> CopyOf(IDictionary<string, object> source)
    {
        var copy = (IDictionary<string, object?>)new ExpandoObject();
        foreach (var (name, value) in source)
        {
            copy.Add(name, value);
        }

        return copy!;
    }

    static JsonSchemaProperty GetItemSchemaProperty(JsonSchemaProperty schemaProperty)
    {
        if (schemaProperty.Item is not { } item)
        {
            return schemaProperty;
        }

        if (item is JsonSchemaProperty property)
        {
            return property;
        }

        var actualItem = item.ActualSchema;
        var itemSchemaProperty = new JsonSchemaProperty
        {
            Type = actualItem.Type,
            Format = actualItem.Format,
            Item = actualItem.Item
        };
        foreach (var itemProperty in actualItem.GetFlattenedProperties())
        {
            itemSchemaProperty.Properties[itemProperty.Name] = itemProperty;
        }

        return itemSchemaProperty;
    }

    ValueProvider<AppendedEvent> Resolve(JsonSchemaProperty targetSchemaProperty, string expression, bool isKey, bool fallBackToPropertyConversion = false)
    {
        if (TemplateExpression.IsTemplate(expression))
        {
            return ResolveTemplate(targetSchemaProperty, expression);
        }

        var resolver = Array.Find(_resolvers, _ => _.CanResolve(expression));
        ThrowIfUnsupportedEventValueExpression(targetSchemaProperty, expression, resolver);
        return e =>
        {
            var value = resolver!.Resolve(expression)(e);
            var converted = Convert(targetSchemaProperty, value, isKey, resolver is EventContentExpressionResolver ? expression : null);
            return fallBackToPropertyConversion && converted is UnresolvableKey
                ? Convert(targetSchemaProperty, value)
                : converted;
        };
    }

    void ThrowIfUnsupportedEventValueExpression(JsonSchemaProperty targetSchemaProperty, string expression, IEventValueProviderExpressionResolver? resolver)
    {
        if (resolver == default)
        {
            logger.UnsupportedEventValueExpression(expression, targetSchemaProperty.Type);
            throw new UnsupportedEventValueExpression(targetSchemaProperty, expression);
        }
    }

    ValueProvider<AppendedEvent> ResolveTemplate(JsonSchemaProperty targetSchemaProperty, string expression)
    {
        if (!TemplateExpression.IsStringTarget(targetSchemaProperty, typeFormats))
        {
            throw new InvalidTemplateExpression("templates require a string target");
        }

        return _templateResolver.Resolve(expression);
    }

    object Convert(JsonSchemaProperty schemaProperty, object input, bool isKey = false, string? sourceProperty = null)
    {
        if (input is null)
        {
            return null!;
        }

        var targetType = TargetTypeFor(schemaProperty);
        if (input is DateTimeOffset timestamp && schemaProperty.Type.HasFlag(JsonObjectType.String) && targetType == typeof(string))
        {
            return timestamp.ToString("O", CultureInfo.InvariantCulture);
        }

        if (input is ExpandoObject)
        {
            return ConvertObject(schemaProperty, (input as IDictionary<string, object>)!, targetType, isKey, sourceProperty);
        }

        if (targetType is null)
        {
            return input is string && schemaProperty.Type == JsonObjectType.String ? input : ConvertCollection(schemaProperty, input, isKey);
        }

        if (isKey && KeyValueProviders.IsTemporalKeyType(targetType))
        {
            return KeyValueProviders.CheckTemporalKey(targetType, input, sourceProperty ?? schemaProperty.Name)!;
        }

        if (!isKey)
        {
            return ConvertPropertyValue(schemaProperty, targetType, input);
        }

        if (input is string text)
        {
            if (targetType == typeof(string))
            {
                return text;
            }

            return schemaProperty.Type == JsonObjectType.String
                ? ConvertLegacyKeyText(schemaProperty, targetType, text)
                : DecimalValues.ConvertTo(targetType, text);
        }

        if (input is DateTimeOffset && (KeyValueProviders.IsTemporalKeyType(targetType) || targetType == typeof(DateTime)) &&
            PropertyValueConversion.TryConvert(targetType, input, out var temporal))
        {
            return temporal!;
        }

        return DecimalValues.ConvertTo(targetType, input);
    }

    object ConvertPropertyValue(JsonSchemaProperty schemaProperty, Type targetType, object input)
    {
        var isProtected = ConverterSchemas.HasProtectedValueMetadata(schemaProperty);
        if (isProtected && input is not string)
        {
            return (KeyValueProviders.IsTemporalKeyType(targetType) || targetType == typeof(DateTime)) &&
                PropertyValueConversion.TryConvert(targetType, input, out var temporal)
                    ? temporal!
                    : DecimalValues.ConvertTo(targetType, input);
        }

        if (PropertyValueConversion.TryConvert(targetType, input, out var converted))
        {
            return converted!;
        }

        var preservesText = isProtected || ConverterSchemas.EnumerationOf(ConverterSchemas.ResolveNullable(schemaProperty)) is not null;
        if (preservesText && input is string { Length: 0 })
        {
            return null!;
        }

        logger.EventValueLeftUnconverted(schemaProperty.Name, targetType.Name, input.GetType().Name);
        return preservesText && input is string ? input : null!;
    }

    object ConvertLegacyKeyText(JsonSchemaProperty schemaProperty, Type targetType, string text)
    {
        try
        {
            if ((targetType != typeof(DateTime) && targetType != typeof(Guid)) ||
                (text.Length != 0 && TypeConversion.TryConvert(targetType, text, out _)))
            {
                return TypeConversion.Convert(targetType, text);
            }
        }
        catch (Exception exception) when (exception is FormatException or InvalidCastException or NotSupportedException)
        {
            logger.EventValueLeftUnconverted(schemaProperty.Name, targetType.Name, exception.GetType().Name);
            return text;
        }

        logger.EventValueLeftUnconverted(schemaProperty.Name, targetType.Name, nameof(FormatException));
        return text;
    }

    object ConvertObject(JsonSchemaProperty schemaProperty, IDictionary<string, object> expandoObject, Type? targetType, bool isKey, string? sourceProperty)
    {
        if (TryGetWrappedScalarValue(expandoObject, schemaProperty, typeFormats, out var conceptValue))
        {
            return Convert(schemaProperty, conceptValue!, isKey, sourceProperty);
        }

        if (!isKey && targetType is not null && targetType != typeof(string) && !typeFormats.IsComplexFormat(schemaProperty.Format) && !ConverterSchemas.HasProtectedValueMetadata(schemaProperty))
        {
            return ConvertPropertyValue(schemaProperty, targetType, expandoObject);
        }

        var properties = schemaProperty.IsArray
            ? schemaProperty.Item!.GetFlattenedProperties()
            : schemaProperty.GetFlattenedProperties();

        // The input belongs to the event. Copy it on the first change and never write to it.
        var fields = expandoObject;
        foreach (var property in properties)
        {
            // A value does not necessarily carry every property declared by the schema. Only convert
            // properties that are actually present on the value; absent ones are simply not part of
            // this concrete shape and must not be accessed by indexer (which would throw).
            if (expandoObject.TryGetValue(property.Name, out var propertyValue))
            {
                var converted = Convert(property, propertyValue, isKey);
                if (converted is UnresolvableKey)
                {
                    return converted;
                }

                if (ReferenceEquals(converted, propertyValue))
                {
                    continue;
                }

                if (ReferenceEquals(fields, expandoObject))
                {
                    fields = CopyOf(expandoObject);
                }

                fields[property.Name] = converted;
            }
        }

        return fields;
    }

    object ConvertCollection(JsonSchemaProperty schemaProperty, object input, bool isKey)
    {
        var inputType = input.GetType();
        if (IsDictionary(input, inputType) || !inputType.IsEnumerable())
        {
            return input;
        }

        var itemSchemaProperty = GetItemSchemaProperty(schemaProperty);
        var children = new List<object>();
        foreach (var child in (input as IEnumerable)!)
        {
            var converted = Convert(itemSchemaProperty, child, isKey);
            if (converted is UnresolvableKey)
            {
                return converted;
            }

            children.Add(converted);
        }

        return children;
    }
}
