// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;
using System.Text.Json;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Renders stored schema documents as JSON.
/// </summary>
internal static class StoredSchemaJson
{
    /// <summary>
    /// Renders a stored schema with every double in its shortest form that reads back as the same value.
    /// </summary>
    /// <param name="schema">The stored schema.</param>
    /// <returns>The schema JSON.</returns>
    /// <remarks>
    /// The MongoDB driver writes doubles with 17 digits, so a declared 0.1 comes back as 0.10000000000000001.
    /// Schemas are compared by the exact value of their numbers, which would make an unchanged schema look changed.
    /// </remarks>
    internal static string ToSchemaJson(this BsonDocument schema)
    {
        var json = Encoding.UTF8.GetBytes(schema.ToJson());
        var reader = new Utf8JsonReader(json);
        var result = new StringBuilder(json.Length);
        var copied = 0;
        while (reader.Read())
        {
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

    static string Shortest(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        return text.Contains('.') || text.Contains('E') ? text : $"{text}.0";
    }
}
