// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Json;

/// <summary>
/// Tracks properties supplied by schema defaults rather than event JSON, without changing legacy expando reads.
/// </summary>
public static class DefaultedJsonProperties
{
    static readonly ConditionalWeakTable<ExpandoObject, HashSet<string>> _names = new();

    /// <summary>Determines whether a path crosses a property supplied by a schema default.</summary>
    /// <param name="content">The converted event content.</param>
    /// <param name="path">The event property path.</param>
    /// <returns>Whether any segment was defaulted.</returns>
    public static bool Contains(ExpandoObject content, PropertyPath path)
    {
        object? current = content;
        foreach (var segment in path.Segments)
        {
            if (current is ExpandoObject expando && _names.TryGetValue(expando, out var names) && names.Contains(segment.Value))
            {
                return true;
            }

            current = current is IDictionary<string, object?> dictionary && dictionary.TryGetValue(segment.Value, out var value) ? value : null;
        }

        return false;
    }

    /// <summary>Removes defaulted fields from an event document before another JSON conversion.</summary>
    /// <param name="document">The JSON rendition to prune.</param>
    /// <param name="source">The converted JSON whose defaults must not become explicit values.</param>
    public static void OmitFrom(JsonObject document, ExpandoObject source)
    {
        if (_names.TryGetValue(source, out var names))
        {
            foreach (var name in names)
            {
                document.Remove(name);
            }
        }

        foreach (var (name, value) in (IDictionary<string, object?>)source)
        {
            if (document[name] is JsonObject child && value is ExpandoObject nested)
            {
                OmitFrom(child, nested);
            }
        }
    }

    /// <summary>Prepares event content without turning schema defaults into explicit values.</summary>
    /// <param name="source">The converted event content.</param>
    /// <returns>The input or a copy with defaulted fields omitted.</returns>
    public static ExpandoObject ForPersistence(ExpandoObject source)
    {
        var content = (IDictionary<string, object?>)source;
        _names.TryGetValue(source, out var names);
        ExpandoObject? copy = null;
        foreach (var (name, value) in content)
        {
            if (names?.Contains(name) == true)
            {
                ((IDictionary<string, object?>)(copy ??= Copy(content))).Remove(name);
            }
            else if (value is ExpandoObject nested && ForPersistence(nested) is var updated && !ReferenceEquals(nested, updated))
            {
                ((IDictionary<string, object?>)(copy ??= Copy(content)))[name] = updated;
            }
        }

        return copy ?? source;
    }

    /// <summary>Records a field supplied by a schema default.</summary>
    /// <param name="content">The converted object.</param>
    /// <param name="name">The field supplied by the default.</param>
    internal static void Record(ExpandoObject content, string name) => _names.GetOrCreateValue(content).Add(name);

    static ExpandoObject Copy(IDictionary<string, object?> source)
    {
        var copy = new ExpandoObject();
        var target = (IDictionary<string, object?>)copy;
        foreach (var pair in source)
        {
            target.Add(pair);
        }

        return copy;
    }
}
