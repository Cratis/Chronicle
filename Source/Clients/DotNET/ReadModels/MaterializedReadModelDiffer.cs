// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Detects added, modified and removed read model instances by diffing successive materialized windows.
/// </summary>
/// <remarks>
/// The materialized API delivers a full window of instances on every change. Because the deserialized read
/// model no longer carries the last handled event sequence number, change type is determined by comparing the
/// serialized value of each instance — keyed by its <c language="csharp">id</c> property — against the previous window.
/// </remarks>
/// <param name="jsonSerializerOptions">The <see cref="JsonSerializerOptions"/> used to serialize instances for comparison.</param>
public class MaterializedReadModelDiffer(JsonSerializerOptions jsonSerializerOptions)
{
    static readonly string[] _keyPropertyNames = ["id", "_id", "Id"];

    /// <summary>
    /// A 128-bit digest per instance instead of its serialized text: memory per retained row is constant, whatever the row size.
    /// </summary>
    readonly Dictionary<string, Digest> _previous = new(StringComparer.Ordinal);

    /// <summary>
    /// Diff the given window of instances against the previous window.
    /// </summary>
    /// <param name="window">The current window of read model instances.</param>
    /// <returns>The changes between the previous window and this one.</returns>
    public IReadOnlyList<MaterializedReadModelChange> Diff(IEnumerable<object> window)
    {
        var current = new Dictionary<string, (object Instance, Digest Digest)>(StringComparer.Ordinal);
        foreach (var instance in window)
        {
            if (instance is null)
            {
                continue;
            }

            var json = JsonSerializer.SerializeToUtf8Bytes(instance, jsonSerializerOptions);
            var key = ExtractKey(json);
            if (key is not null)
            {
                current[key] = (instance, Digest.Of(json));
            }
        }

        var changes = new List<MaterializedReadModelChange>();

        foreach (var (key, (instance, digest)) in current)
        {
            if (!_previous.TryGetValue(key, out var previousDigest))
            {
                changes.Add(new MaterializedReadModelChange(key, instance, ReadModelChangeType.Added));
            }
            else if (previousDigest != digest)
            {
                changes.Add(new MaterializedReadModelChange(key, instance, ReadModelChangeType.Modified));
            }
        }

        foreach (var removedKey in _previous.Keys.Where(_ => !current.ContainsKey(_)).ToArray())
        {
            changes.Add(new MaterializedReadModelChange(removedKey, null, ReadModelChangeType.Removed));
        }

        _previous.Clear();
        foreach (var (key, value) in current)
        {
            _previous[key] = value.Digest;
        }

        return changes;
    }

    static string? ExtractKey(byte[] json)
    {
        // Scan only the top-level properties; the instance is never materialized as a node tree.
        var reader = new Utf8JsonReader(json);
        if (!reader.Read() || reader.TokenType != JsonTokenType.StartObject)
        {
            return null;
        }

        var found = new string?[_keyPropertyNames.Length];
        while (reader.Read() && reader.TokenType == JsonTokenType.PropertyName)
        {
            var index = IndexOfKeyProperty(ref reader);
            reader.Read();
            if (index >= 0 && found[index] is null)
            {
                found[index] = reader.TokenType switch
                {
                    JsonTokenType.String => reader.GetString(),
                    JsonTokenType.Number => Encoding.UTF8.GetString(reader.ValueSpan),
                    JsonTokenType.True => "true",
                    JsonTokenType.False => "false",
                    JsonTokenType.Null => null,
                    _ => JsonNode.Parse(ref reader)?.ToString()
                };
                continue;
            }

            reader.Skip();
        }

        return found.FirstOrDefault(_ => _ is not null);
    }

    static int IndexOfKeyProperty(ref Utf8JsonReader reader)
    {
        for (var i = 0; i < _keyPropertyNames.Length; i++)
        {
            if (reader.ValueTextEquals(_keyPropertyNames[i]))
            {
                return i;
            }
        }

        return -1;
    }

    [StructLayout(LayoutKind.Auto)]
    readonly record struct Digest(ulong First, ulong Second)
    {
        public static Digest Of(byte[] json)
        {
            Span<byte> hash = stackalloc byte[SHA256.HashSizeInBytes];
            SHA256.HashData(json, hash);
            return new(BitConverter.ToUInt64(hash[..8]), BitConverter.ToUInt64(hash[8..16]));
        }
    }
}
