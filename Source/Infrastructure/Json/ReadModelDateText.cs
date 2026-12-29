// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Json;

/// <summary>
/// Shortens only released date and time representations in client read model JSON.
/// </summary>
internal static class ReadModelDateText
{
    /// <summary>
    /// Gets the CLR type for a date-only or time-only schema.
    /// </summary>
    /// <param name="schema">The schema describing the value.</param>
    /// <returns>The target type, or null for other formats.</returns>
    internal static Type? TargetType(JsonSchema schema) =>
        (schema.Format ?? ConverterSchemas.FormatOf(ConverterSchemas.ResolveNullable(schema)))?.TrimEnd('?') switch
        {
            "date" => typeof(DateOnly),
            "time" => typeof(TimeOnly),
            _ => null
        };

    /// <summary>
    /// Shortens a released date or time held in a JSON value.
    /// </summary>
    /// <param name="value">The released value.</param>
    /// <param name="schema">The schema describing the value.</param>
    /// <returns>The short text, or null when the value should be left alone.</returns>
    internal static string? Shorten(JsonValue value, JsonSchema schema)
    {
        if (TargetType(schema) is not { } target) return null;
        var text = value.TryGetValue<string>(out var released) ? released : null;
        if (text is null && value.TryGetValue<DateTime>(out var dateTime))
        {
            text = dateTime.ToString("O", CultureInfo.InvariantCulture);
        }

        return text is not null ? Shorten(text, target) : null;
    }

    /// <summary>
    /// Shortens a released date or time held as text.
    /// </summary>
    /// <param name="text">The released text.</param>
    /// <param name="schema">The schema describing the value.</param>
    /// <returns>The short text, or null when the value should be left alone.</returns>
    internal static string? Shorten(string text, JsonSchema schema) =>
        TargetType(schema) is { } target ? Shorten(text, target) : null;

    static string? Shorten(string text, Type target) =>
        SchemaScalarConverter.FromReleasedDateText(text, target) is { } typed
            ? JsonSerializer.SerializeToElement(typed).GetString()
            : null;
}
