// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.Namespaces;

/// <summary>
/// Identifies grain keys scoped to an event store namespace.
/// </summary>
internal static class NamespaceGrainKeys
{
    /// <summary>
    /// Determines whether a grain key belongs to the specified namespace.
    /// </summary>
    /// <param name="id">The grain identifier.</param>
    /// <param name="eventStore">The event store the namespace belongs to.</param>
    /// <param name="namespace">The namespace to match.</param>
    /// <returns>Whether the key belongs to the namespace.</returns>
    internal static bool BelongsTo(GrainId id, EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        var key = KeyText(id);
        if (key.StartsWith('{'))
        {
            return MatchesJsonKey(key, eventStore, @namespace);
        }

        var parts = key.Split(KeyHelper.Separator);
        for (var i = 0; i < parts.Length - 1; i++)
        {
            if (MatchesScope(parts[i], parts[i + 1], eventStore, @namespace))
            {
                return true;
            }
        }

        return false;
    }

    static string KeyText(GrainId id)
    {
        if ((id.TryGetIntegerKey(out _, out var extension) && !string.IsNullOrEmpty(extension)) ||
            (id.TryGetGuidKey(out _, out extension) && !string.IsNullOrEmpty(extension)))
        {
            return extension;
        }

        return id.Key.ToString();
    }

    static bool MatchesJsonKey(string key, EventStoreName eventStore, EventStoreNamespaceName @namespace)
    {
        try
        {
            using var document = JsonDocument.Parse(key);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                   root.TryGetProperty("EventStore", out var storePart) && storePart.ValueKind == JsonValueKind.String &&
                   root.TryGetProperty("Namespace", out var namespacePart) && namespacePart.ValueKind == JsonValueKind.String &&
                   MatchesScope(storePart.GetString(), namespacePart.GetString(), eventStore, @namespace);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    static bool MatchesScope(string? storePart, string? namespacePart, EventStoreName eventStore, EventStoreNamespaceName @namespace) =>
        string.Equals(storePart, eventStore.Value, StringComparison.Ordinal) &&
        string.Equals(namespacePart, @namespace.Value, StringComparison.OrdinalIgnoreCase);
}
