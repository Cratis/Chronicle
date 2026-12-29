// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Converts schemas to and from their stored documents.
/// </summary>
internal static class StoredSchemaJson
{
    /// <summary>
    /// The number of significant digits a stored number can have.
    /// </summary>
    internal const int SupportedDigits = 34;

    const string DecimalKey = "$numberDecimal";
    const string DoubleKey = "$numberDouble";

    /// <summary>
    /// A stored decimal is written as an object, which adds a level to a schema that already is as deep as a schema can be.
    /// </summary>
    static readonly JsonReaderOptions _storedOptions = new() { MaxDepth = 128 };

    /// <summary>
    /// Converts a schema to the document to store, keeping the exact value of every number that can be kept.
    /// </summary>
    /// <param name="schema">The schema to store.</param>
    /// <returns>The document to store.</returns>
    /// <remarks>
    /// The MongoDB driver stores a number as a 64-bit integer or a double. Only a number neither of them keeps is stored as a Decimal128;
    /// everything else is stored exactly as the driver parses it. A number a Decimal128 cannot keep either is left to the driver.
    /// Converting what <see cref="ToSchemaJson"/> returns gives equal numbers, so a schema that was read can be found again by its value.
    /// </remarks>
    internal static BsonDocument ToSchemaDocument(this JsonSchema schema)
    {
        var json = Encoding.UTF8.GetBytes(schema.ToJson());
        var reader = new Utf8JsonReader(json);
        var result = new StringBuilder(json.Length);
        var copied = 0;
        var isDouble = false;
        var previous = JsonTokenType.None;
        while (reader.Read())
        {
            if (reader.TokenType is JsonTokenType.Number && !isDouble && TryReplace(Encoding.UTF8.GetString(reader.ValueSpan), out var replacement))
            {
                var start = (int)reader.TokenStartIndex;
                result.Append(Encoding.UTF8.GetString(json, copied, start - copied)).Append(replacement);
                copied = start + reader.ValueSpan.Length;
            }

            // This is the only key of the driver's own notation that takes a number the driver would change. It asks for a double.
            // The driver only looks for its notation in the first key of an object.
            isDouble = previous is JsonTokenType.StartObject && reader.TokenType is JsonTokenType.PropertyName && reader.ValueTextEquals(DoubleKey);
            previous = reader.TokenType;
        }

        return BsonDocument.Parse(result.Append(Encoding.UTF8.GetString(json, copied, json.Length - copied)).ToString());
    }

    /// <summary>
    /// Finds the first number that would lose digits when the schema is stored.
    /// </summary>
    /// <param name="schema">The schema to store.</param>
    /// <returns>The JSON path of the number, or <see langword="null"/> when every number is kept.</returns>
    /// <remarks>Annotations such as examples are not looked at, because they are never compared with a later registration.</remarks>
    internal static string? FindNumberThatLosesDigits(this JsonSchema schema) =>
        FindNumberThatLosesDigits(JsonSchemaAnnotations.RemoveAnnotations(schema.Node));

    /// <summary>
    /// Renders a stored schema with every double in its shortest form that reads back as the same value.
    /// </summary>
    /// <param name="schema">The stored schema.</param>
    /// <returns>The schema JSON.</returns>
    /// <remarks>
    /// The MongoDB driver writes doubles with 17 digits, so a declared 0.1 comes back as 0.10000000000000001.
    /// Schemas are compared by the exact value of their numbers, which would make an unchanged schema look changed.
    /// A Decimal128 is written as a plain number again.
    /// </remarks>
    internal static string ToSchemaJson(this BsonDocument schema)
    {
        var json = Encoding.UTF8.GetBytes(schema.ToJson());
        var reader = new Utf8JsonReader(json, _storedOptions);
        var result = new StringBuilder(json.Length);
        var copied = 0;
        while (reader.Read())
        {
            if (reader.TokenType is JsonTokenType.StartObject && TryReadDecimal(reader, out var number, out var end))
            {
                result.Append(Encoding.UTF8.GetString(json, copied, (int)reader.TokenStartIndex - copied)).Append(number);
                copied = end;
                continue;
            }

            // The driver writes integers without a decimal point or an exponent. They are exact already.
            if (reader.TokenType is not JsonTokenType.Number || reader.ValueSpan.IndexOfAny((byte)'.', (byte)'E') < 0)
            {
                continue;
            }

            var start = (int)reader.TokenStartIndex;
            result.Append(Encoding.UTF8.GetString(json, copied, start - copied)).Append(Shortest(reader.GetDouble()));
            copied = start + reader.ValueSpan.Length;
        }

        return result.Append(Encoding.UTF8.GetString(json, copied, json.Length - copied)).ToString();
    }

    static string? FindNumberThatLosesDigits(JsonNode? node) => node switch
    {
        JsonObject properties => properties.Select(_ => FindNumberThatLosesDigits(_.Value)).FirstOrDefault(_ => _ is not null),
        JsonArray items => items.Select(FindNumberThatLosesDigits).FirstOrDefault(_ => _ is not null),
        JsonValue value when value.GetValueKind() is JsonValueKind.Number && LosesDigits(value.ToJsonString()) => value.GetPath(),
        _ => null
    };

    static bool LosesDigits(string number) => !IsKeptByTheDriver(number) && !TryReplace(number, out _);

    static bool IsKeptByTheDriver(string number) =>
        IsInteger(number)
            ? long.TryParse(number, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)
            : IsKeptByADouble(number, out _);

    /// <summary>
    /// Gets what to store instead of a number the driver would change or refuse.
    /// </summary>
    /// <param name="number">The declared number.</param>
    /// <param name="replacement">The JSON to store instead.</param>
    /// <returns>Whether there is a replacement that keeps the value.</returns>
    static bool TryReplace(string number, out string replacement)
    {
        replacement = string.Empty;
        if (IsKeptByTheDriver(number))
        {
            return false;
        }

        // The driver refuses a whole number above 64 bits. A double is read back as a double, so it has to be stored as one.
        if (IsKeptByADouble(number, out var value))
        {
            replacement = Shortest(value);
            return true;
        }

        if (!TryGetDecimal(number, out var exact))
        {
            return false;
        }

        replacement = $$"""{"{{DecimalKey}}":"{{exact}}"}""";
        return true;
    }

    static bool IsInteger(string number) => number.AsSpan().IndexOfAny('.', 'e', 'E') < 0;

    static bool IsKeptByADouble(string number, out double value)
    {
        value = double.Parse(number, CultureInfo.InvariantCulture);
        if (value == 0)
        {
            // A number too small for a double also becomes zero.
            return number.TakeWhile(_ => _ is not ('e' or 'E')).All(_ => _ is '-' or '.' or '0');
        }

        return double.IsFinite(value) && IsSameNumber(number, Shortest(value));
    }

    static bool TryGetDecimal(string number, out Decimal128 value) =>
        Decimal128.TryParse(number, out value) && !Decimal128.IsInfinity(value) && IsSameNumber(number, value.ToString());

    static bool IsSameNumber(string first, string second) =>
        first == second || JsonNode.DeepEquals(JsonNode.Parse(first), JsonNode.Parse(second));

    static bool TryReadDecimal(Utf8JsonReader reader, out string number, out int end)
    {
        number = string.Empty;
        end = 0;
        if (!reader.Read() || reader.TokenType is not JsonTokenType.PropertyName || !reader.ValueTextEquals(DecimalKey) ||
            !reader.Read() || reader.TokenType is not JsonTokenType.String ||
            !Decimal128.TryParse(reader.GetString(), out var value) || Decimal128.IsNaN(value) || Decimal128.IsInfinity(value) ||
            !reader.Read() || reader.TokenType is not JsonTokenType.EndObject)
        {
            return false;
        }

        number = PlainText(value.ToString());
        end = (int)reader.TokenStartIndex + 1;
        return true;
    }

    /// <summary>
    /// Writes a number without an exponent when a decimal can hold it, as the serializers do. Read models are compared by their text.
    /// </summary>
    /// <param name="number">The number to write.</param>
    /// <returns>The text of the number.</returns>
    static string PlainText(string number)
    {
        if (!decimal.TryParse(number, NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return number;
        }

        var text = value.ToString(CultureInfo.InvariantCulture);
        return IsSameNumber(number, text) ? text : number;
    }

    static string Shortest(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        return text.Contains('.') || text.Contains('E') ? text : $"{text}.0";
    }
}
