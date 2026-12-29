// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Removes the time zone from the dates and times an external service returns, so they can be read as the date or time of the read model.
/// </summary>
/// <remarks>
/// Every gRPC timestamp is read as UTC text, and an HTTP service may answer with a timestamp as well. The date and the time are kept as
/// the service wrote them: midnight on 2 January at +02:00 is 2 January, although it is still 1 January in UTC.
/// </remarks>
internal static class ExternalServiceDates
{
    /// <summary>
    /// Removes the time zone from every date-only and time-only value the read model schema declares.
    /// </summary>
    /// <param name="state">The state read back from the external service. It is changed in place.</param>
    /// <param name="schema">The schema of the read model.</param>
    internal static void RemoveTimeZones(JsonObject state, JsonSchema schema) => WithoutTimeZones(state, schema);

    static JsonNode? WithoutTimeZones(JsonNode? value, JsonSchema schema)
    {
        var actual = ConverterSchemas.ResolveNullable(schema).ActualTypeSchema;
        switch (value)
        {
            case JsonObject json:
                var properties = actual.GetFlattenedProperties().ToArray();
                foreach (var (name, child) in json.ToArray())
                {
                    var member = Array.Find(properties, property => property.Name.Equals(name, StringComparison.OrdinalIgnoreCase)) ?? actual.AdditionalPropertiesSchema;
                    if (member is null) continue;
                    var updated = WithoutTimeZones(child, member);
                    if (!ReferenceEquals(updated, child)) json[name] = updated;
                }

                return json;

            case JsonArray array when actual.Item is { } item:
                for (var index = 0; index < array.Count; index++)
                {
                    var updated = WithoutTimeZones(array[index], item);
                    if (!ReferenceEquals(updated, array[index])) array[index] = updated;
                }

                return array;

            case JsonValue scalar when scalar.TryGetValue<string>(out var text) && ShortTextOf(text, ReadModelDateText.TargetType(schema)) is { } shortText:
                return JsonValue.Create(shortText);

            default:
                return value;
        }
    }

    static string? ShortTextOf(string text, Type? target)
    {
        // Text that can be read already is left alone, and so is text that lacks the date or the time: reading it gives the error.
        // Parsing such text here would add today's date or midnight instead.
        if (target is null || !DateTimeOffset.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var moment)) return null;
        var readsAsDate = DateOnly.TryParse(text, CultureInfo.InvariantCulture, out _);
        if (target == typeof(DateOnly))
        {
            var startsWithDate = text.Length > 10 && DateOnly.TryParseExact(text.AsSpan(0, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _);
            return readsAsDate || !startsWithDate ? null : moment.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        }

        return readsAsDate || TimeOnly.TryParse(text, CultureInfo.InvariantCulture, out _) ? null : moment.ToString("HH:mm:ss.FFFFFFF", CultureInfo.InvariantCulture);
    }
}
