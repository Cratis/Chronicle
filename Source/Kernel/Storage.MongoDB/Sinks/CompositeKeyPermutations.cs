// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Bounds equality probes for order-sensitive MongoDB document ids.
/// </summary>
internal static class CompositeKeyPermutations
{
    const int MaxChildOrderings = 120;

    /// <summary>
    /// Produces every element order, identity first, for at most five parts.
    /// </summary>
    /// <param name="id">The write-path BSON id.</param>
    /// <returns>The permutations, or none when the cap is exceeded.</returns>
    internal static IReadOnlyList<BsonDocument> For(BsonDocument id) => id.ElementCount > 5 ? [] : Permute(id.Elements.ToArray()).ToArray();

    /// <summary>
    /// Produces canonical-first orderings, including nested documents. Beyond 120 orderings, only the canonical and supplied forms are used.
    /// </summary>
    /// <param name="identifier">The write-path BSON child identifier.</param>
    /// <returns>The bounded list of candidate identifiers.</returns>
    internal static IReadOnlyList<BsonDocument> ForChildIdentifier(BsonDocument identifier)
    {
        var canonical = Canonicalize(identifier);
        if (CountOrderings(canonical) > MaxChildOrderings)
        {
            return canonical.Equals(identifier) ? [canonical] : [canonical, identifier];
        }

        return OrderDocuments(canonical).ToArray();
    }

    static BsonDocument Canonicalize(BsonDocument identifier) => new(identifier.Elements
        .OrderBy(element => element.Name, StringComparer.Ordinal)
        .Select(element => element.Value is BsonDocument nested ? new BsonElement(element.Name, Canonicalize(nested)) : element));

    static int CountOrderings(BsonDocument identifier)
    {
        if (identifier.ElementCount > 5)
        {
            return MaxChildOrderings + 1;
        }

        var total = 1;
        for (var part = 2; part <= identifier.ElementCount; part++)
        {
            total *= part;
        }

        foreach (var element in identifier.Elements)
        {
            if (element.Value is BsonDocument nested)
            {
                total *= CountOrderings(nested);
                if (total > MaxChildOrderings)
                {
                    break;
                }
            }
        }

        return total;
    }

    static IEnumerable<BsonDocument> OrderDocuments(BsonDocument identifier) =>
        Permute(identifier.Elements.ToArray()).SelectMany(ordering => OrderNestedDocuments(ordering.Elements.ToArray(), 0));

    static IEnumerable<BsonDocument> OrderNestedDocuments(BsonElement[] elements, int index)
    {
        if (index == elements.Length)
        {
            yield return new BsonDocument();
            yield break;
        }

        var element = elements[index];
        foreach (var value in OrderNestedValue(element.Value))
        {
            foreach (var tail in OrderNestedDocuments(elements, index + 1))
            {
                yield return new BsonDocument { [element.Name] = value }.AddRange(tail.Elements);
            }
        }
    }

    static IEnumerable<BsonValue> OrderNestedValue(BsonValue value) => value is BsonDocument nested ? OrderDocuments(nested) : [value];

    static IEnumerable<BsonDocument> Permute(BsonElement[] elements)
    {
        if (elements.Length == 0)
        {
            yield return new BsonDocument();
            yield break;
        }

        for (var index = 0; index < elements.Length; index++)
        {
            var remaining = elements.Where((_, position) => position != index).ToArray();
            foreach (var tail in Permute(remaining))
            {
                yield return new BsonDocument { elements[index] }.AddRange(tail.Elements);
            }
        }
    }
}
