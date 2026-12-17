// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Concepts;

namespace Cratis.Chronicle.Dynamic;

/// <summary>
/// Compares materialized projection keys by value, including composite keys and scalar type conversions.
/// </summary>
public static class KeyValueEquality
{
    /// <summary>
    /// Compares a stored key with a lookup key without requiring either key to implement <see cref="IConvertible"/>.
    /// </summary>
    /// <remarks>
    /// Strings are opaque identifiers; only a composite on either side enables JSON-aware structural comparison.
    /// </remarks>
    /// <param name="storedKey">The stored key.</param>
    /// <param name="key">The key to look up.</param>
    /// <returns>Whether the keys represent the same value.</returns>
    public static bool AreEqual(object? storedKey, object? key)
    {
        if (!TryPrepareKey(storedKey, out var stored) || !TryPrepareKey(key, out var lookup)) return false;

        if (StructuralKeyEquality.IsComposite(stored) || StructuralKeyEquality.IsComposite(lookup))
        {
            return StructuralKeyEquality.AreEqual(stored, lookup);
        }

        if (Equals(stored, lookup)) return true;
        if (stored is null || lookup is null) return false;

        if (stored.GetType() != lookup.GetType() && ScalarKeyEquality.AreEquivalent(stored, lookup)) return true;
        if (IsScalar(stored) && IsScalar(lookup)) return false;
        return HaveSameJsonValue(stored, lookup);
    }

    static bool TryPrepareKey(object? value, out object? prepared)
    {
        while (value?.IsConcept() == true) value = value.GetConceptValue();
        prepared = value;
        if (value is not JsonValue node) return true;

        try
        {
            prepared = JsonSerializer.SerializeToElement(node);
            return true;
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            return false;
        }
    }

    static bool HaveSameJsonValue(object storedKey, object key)
    {
        try
        {
            // The structural branch handles composite keys and their JSON text forms. This fallback compares JSON scalars by value.
            var storedValue = AsJsonValue(storedKey);
            var lookupValue = AsJsonValue(key);
            return JsonElement.DeepEquals(storedValue, lookupValue);
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException or InvalidOperationException or ArgumentException)
        {
            // A key without a serializable representation only matches through value equality above.
            return false;
        }
    }

    static bool IsScalar(object value) => value switch
    {
        string or Guid or DateTime or DateTimeOffset or DateOnly or TimeOnly or TimeSpan or decimal or Enum => true,
        _ => value.GetType().IsPrimitive
    };

    static JsonElement AsJsonValue(object value) => JsonSerializer.SerializeToElement(value);
}
