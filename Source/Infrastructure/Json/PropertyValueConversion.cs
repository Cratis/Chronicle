// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Schemas;
using Cratis.Concepts;
using Cratis.Types;

namespace Cratis.Chronicle.Json;

/// <summary>
/// Converts supplied values for typed properties without substituting defaults on failure.
/// </summary>
internal static class PropertyValueConversion
{
    /// <summary>
    /// Try converting a value, keeping the UTC day and time when taking parts of an instant.
    /// </summary>
    /// <param name="targetType">The declared type.</param>
    /// <param name="input">The supplied value.</param>
    /// <param name="result">The converted value, or null on failure.</param>
    /// <param name="roundDecimal">Whether to use the legacy binary floating-point to decimal rounding.</param>
    /// <returns>Whether the value could be converted.</returns>
    internal static bool TryConvert(Type targetType, object input, out object? result, bool roundDecimal = true)
    {
        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        var value = input.IsConcept() ? input.GetConceptValue() : input;
        result = null;
        if (value is null || (value is string { Length: 0 } && type != typeof(string)))
        {
            return false;
        }

        if (TryConvertTemporal(type, value) is { } temporal)
        {
            result = temporal;
            return true;
        }

        try
        {
            if (type == typeof(decimal) && value is double or float)
            {
                result = value switch
                {
                    _ when roundDecimal => DecimalValues.ToDecimal(value),
                    double number => DecimalValues.FromDouble(number),
                    float number => DecimalValues.FromSingle(number),
                    _ => null
                };
                return true;
            }

            return TypeConversion.TryConvert(targetType, value, out result);
        }
        catch (Exception exception) when (exception is FormatException or OverflowException or NotSupportedException or ArgumentException or InvalidCastException)
        {
            return false;
        }
    }

    /// <summary>
    /// Prepares a value for being written to a property with the given schema.
    /// </summary>
    /// <param name="schema">The schema of the property, if known.</param>
    /// <param name="formats">The known type formats.</param>
    /// <param name="value">The value to prepare.</param>
    /// <returns>The value to write.</returns>
    internal static object? PrepareForWrite(JsonSchema? schema, ITypeFormats formats, object? value) =>
        PrepareForWrite(schema, formats, value, isDocumentMember: false);

    /// <summary>
    /// Prepares a value for being written to a property of the given type.
    /// </summary>
    /// <param name="targetType">The type of the property, if known.</param>
    /// <param name="value">The value to prepare.</param>
    /// <returns>The value to write, or null when text or a temporal value cannot be converted.</returns>
    internal static object? PrepareForWrite(Type? targetType, object? value)
    {
        if (targetType is null || value is null) return value;

        var type = Nullable.GetUnderlyingType(targetType) ?? targetType;
        var mustConvert = (value is string && type != typeof(string)) ||
            type == typeof(DateTime) || type == typeof(DateOnly) || type == typeof(TimeOnly) || type == typeof(DateTimeOffset) || type == typeof(TimeSpan);
        if (!mustConvert) return value;

        return TryConvert(targetType, value, out var converted) ? converted : null;
    }

    static object? PrepareForWrite(JsonSchema? schema, ITypeFormats formats, object? value, bool isDocumentMember)
    {
        if (schema is null || value is null || ConverterSchemas.HasProtectedValueMetadata(schema) || schema.IsDictionary) return value;
        schema = ConverterSchemas.ResolveNullable(schema);

        if (value is ExpandoObject document)
        {
            var properties = ConverterSchemas.ObjectSchemaOf(schema).GetFlattenedPropertiesByExactName();
            var copy = new ExpandoObject();
            var members = (IDictionary<string, object?>)copy;
            foreach (var (name, member) in (IDictionary<string, object?>)document)
            {
                members[name] = properties.TryGetValue(name, out var property)
                    ? PrepareForWrite(property, formats, member, isDocumentMember: true)
                    : member;
            }

            return copy;
        }

        if (value is IEnumerable items and not string && (schema.ActualTypeSchema.Item ?? schema.Item) is { } item)
        {
            if (ConverterSchemas.HasProtectedValueMetadata(item)) return value;
            return items.Cast<object?>().Select(entry => PrepareForWrite(item.Reference ?? item, formats, entry)).ToList();
        }

        var format = ConverterSchemas.FormatOf(schema);
        var target = ConverterSchemas.EffectiveType(schema) switch
        {
            _ when formats.IsKnown(format) => formats.GetTypeForFormat(format),
            JsonObjectType.Boolean => typeof(bool),
            JsonObjectType.Integer when ConverterSchemas.EnumerationOf(schema) is null => typeof(int),
            JsonObjectType.Number => typeof(double),
            _ => null
        };

        return isDocumentMember && target is not null
            ? PrepareDocumentMember(schema, target, value)
            : PrepareForWrite(target, value);
    }

    static object? PrepareDocumentMember(JsonSchema schema, Type target, object value)
    {
        // Preserve legacy key text and timestamps. Document members may also come from reducers,
        // initial state or older stored data, not just from projection value providers.
        if (target == typeof(DateTime) && value is DateTime)
        {
            return value;
        }

        if (target == typeof(Guid) || target == typeof(DateTime) || (value is string && PreservesLegacyScalarText(schema, target)))
        {
            return TryConvert(target, value, out var converted) ? converted : value;
        }

        return PrepareForWrite(target, value);
    }

    /// <summary>
    /// Gets whether the legacy key parser, used by string schemas with a scalar format, can return the raw text.
    /// </summary>
    /// <param name="schema">The schema of the value.</param>
    /// <param name="target">The declared type.</param>
    /// <returns>Whether unreadable text is kept.</returns>
    static bool PreservesLegacyScalarText(JsonSchema schema, Type target) =>
        schema.Type == JsonObjectType.String && !target.IsEnum && (Type.GetTypeCode(target) is TypeCode.Boolean or (>= TypeCode.SByte and <= TypeCode.Decimal));

    static object? TryConvertTemporal(Type target, object value)
    {
        if (target == typeof(DateTimeOffset)) return ToTimestampWithOffset(value);
        if (target == typeof(DateTime) && value is DateOnly day) return MidnightUtc(day);
        if (target != typeof(DateTime) && target != typeof(DateOnly) && target != typeof(TimeOnly)) return null;

        DateTime? dateTime = value switch
        {
            DateTimeOffset timestamp => timestamp.UtcDateTime,
            DateTime timestamp when timestamp.Kind == DateTimeKind.Local => timestamp.ToUniversalTime(),
            DateTime timestamp => timestamp,
            string text => ReadTimestamp(text, target),
            _ => null
        };
        if (dateTime is not { } instant) return null;
        if (target == typeof(DateOnly)) return DateOnly.FromDateTime(instant);
        if (target == typeof(TimeOnly)) return TimeOnly.FromDateTime(instant);
        return instant;
    }

    static DateTimeOffset? ToTimestampWithOffset(object value) => value switch
    {
        DateTimeOffset timestamp => timestamp,
        DateTime timestamp => new DateTimeOffset(AsUtc(timestamp)),
        DateOnly day => new DateTimeOffset(MidnightUtc(day)),
        string text when DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var timestamp) => timestamp,
        _ => null
    };

    static DateTime MidnightUtc(DateOnly day) => day.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

    static DateTime? ReadTimestamp(string text, Type target)
    {
        // Date-only and time-only text use their own parsers unless the text contains a full timestamp.
        if (target != typeof(DateTime) && !text.Contains('T') && !(text.Contains(':') && text.Contains(' ')))
        {
            return null;
        }

        if (!DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out var timestamp))
        {
            return null;
        }

        return timestamp.Kind == DateTimeKind.Local &&
            DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var offset)
                ? offset.UtcDateTime
                : timestamp;
    }

    static DateTime AsUtc(DateTime value) => value.Kind == DateTimeKind.Local
        ? value.ToUniversalTime()
        : DateTime.SpecifyKind(value, DateTimeKind.Utc);
}
