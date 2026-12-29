// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Sinks;

/// <summary>
/// Represents the identity of one instance of a read model in an external service.
/// </summary>
/// <param name="Text">The identity as text. For a composite key it holds every part, ordered by name and separated by '/', so it is the same for the same instance and differs between instances.</param>
/// <param name="Parts">The named parts of a composite key; empty for a key of a single value.</param>
public record ExternalServiceKey(string Text, IReadOnlyDictionary<string, string> Parts)
{
    /// <summary>
    /// Gets a value indicating whether the key is made of named parts.
    /// </summary>
    public bool IsComposite => Parts.Count > 0;

    /// <summary>
    /// Convert a text to the key of a single value.
    /// </summary>
    /// <param name="text">The key text.</param>
    public static implicit operator ExternalServiceKey(string text) => new(text, new Dictionary<string, string>());

    /// <summary>
    /// Creates the key of an instance from the <see cref="Key"/> of its partition.
    /// </summary>
    /// <param name="key">The <see cref="Key"/> to convert.</param>
    /// <returns>The <see cref="ExternalServiceKey"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when a part of a composite key is not a single value.</exception>
    public static ExternalServiceKey From(Key key)
    {
        if (key.Value is not IDictionary<string, object?> parts)
        {
            return new(key.Value?.ToString() ?? string.Empty, new Dictionary<string, string>());
        }

        var texts = new SortedDictionary<string, string>(StringComparer.Ordinal);
        foreach (var (name, value) in parts)
        {
            texts[name] = value switch
            {
                null => string.Empty,
                IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
                ExpandoObject => throw new InvalidOperationException($"The part '{name}' of a composite key must be a single value."),
                _ => value.ToString() ?? string.Empty
            };
        }

        return new(string.Join('/', texts.Values.Select(Uri.EscapeDataString)), texts);
    }

    /// <summary>
    /// Gets the value of a named part, matching the name regardless of casing.
    /// </summary>
    /// <param name="name">The name of the part.</param>
    /// <param name="value">The value, when the key has the part.</param>
    /// <returns>True when the key has the part; false otherwise.</returns>
    public bool TryGetPart(string name, out string value)
    {
        foreach (var (candidate, text) in Parts)
        {
            if (string.Equals(candidate, name, StringComparison.OrdinalIgnoreCase))
            {
                value = text;
                return true;
            }
        }

        value = string.Empty;
        return false;
    }
}
