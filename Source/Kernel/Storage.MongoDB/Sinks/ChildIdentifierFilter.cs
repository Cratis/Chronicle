// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Matches child identifiers following <see cref="KeyValueEquality.AreEqual"/> in the replay cache and in-memory sink (#6330):
/// order-insensitive at every document level within 120 orderings, matching member names as stored (id becomes _id; otherwise case-sensitive)
/// and values in the schema's stored type. Scalars are sent raw and unchanged, except under a collection that is a reference to an
/// array definition, where the engine does not convert them: there both the schema's stored type and the raw value are matched. Under
/// such a collection a composite also matches the untyped shape children were stored in before it was typed (#6787).
/// </summary>
internal static class ChildIdentifierFilter
{
    /// <summary>
    /// Gets whether the value represents a composite identifier.
    /// </summary>
    /// <param name="value">The identifier value.</param>
    /// <returns>Whether the identifier is composite.</returns>
    internal static bool IsComposite(object? value) => value is IDictionary<string, object?>;

    /// <summary>
    /// Builds an equality predicate over a child identifier's stored field and, when applicable, its legacy field.
    /// </summary>
    /// <param name="field">The MongoDB field.</param>
    /// <param name="value">The raw identifier.</param>
    /// <param name="converter">The converter for the read model.</param>
    /// <param name="identifierPath">The schema path of the identifier.</param>
    /// <returns>The identifier predicate.</returns>
    internal static FilterDefinition<BsonDocument> Matching(string field, object value, IMongoDBConverter converter, PropertyPath identifierPath)
    {
        var filter = Builders<BsonDocument>.Filter;
        if (IsComposite(value))
        {
            if (converter.ToStoredChildIdentifier(value, identifierPath) is not BsonDocument stored)
            {
                return filter.Eq(field, value.ToBsonValue());
            }

            var referenced = converter.IsReferencedChildPath(identifierPath);
            var legacy = referenced ? converter.ToBsonValue(ToExpando(value)) as BsonDocument : null;
            var rawField = referenced ? RawField(field, identifierPath) : field;
            var values = Candidates(stored, value, legacy).ToArray();
            var match = filter.In(field, values);
            return rawField == field ? match : filter.Or(match, filter.In(rawField, values));
        }

        var raw = value.ToBsonValue();
        if (converter.IsReferencedChildPath(identifierPath))
        {
            var storedScalar = converter.ToStoredChildIdentifier(value, identifierPath);
            var match = MatchingScalar(field, storedScalar, raw);
            var rawField = RawField(field, identifierPath);
            return rawField == field ? match : filter.Or(match, MatchingScalar(rawField, storedScalar, raw));
        }

        return filter.Eq(field, raw);
    }

    /// <summary>
    /// Gets the field an identifier was stored in when a whole list was written without renaming its members.
    /// </summary>
    /// <param name="field">The MongoDB field the identifier is stored in.</param>
    /// <param name="identifierPath">The schema path of the identifier.</param>
    /// <returns>The field named as the identifier is in the read model, which is the field itself when the two agree.</returns>
    /// <remarks>
    /// Only a collection that is a reference to an array definition was ever written that way, so only there is it asked for.
    /// </remarks>
    internal static string RawField(string field, PropertyPath identifierPath)
    {
        var name = identifierPath.LastSegment.Value;
        var separator = field.LastIndexOf('.') + 1;
        return field[separator..] == name ? field : field[..separator] + name;
    }

    /// <summary>
    /// Builds an array-filter condition for a scalar identifier under a referenced collection, matching the stored and the raw value.
    /// </summary>
    /// <param name="storedIdentifier">The stored BSON identifier.</param>
    /// <param name="rawValue">The raw identifier.</param>
    /// <returns>The array-filter field condition.</returns>
    internal static BsonValue ScalarCondition(BsonValue storedIdentifier, object rawValue)
    {
        var raw = rawValue.ToBsonValue();
        return storedIdentifier.Equals(raw) ? storedIdentifier : new BsonDocument("$in", new BsonArray([storedIdentifier, raw]));
    }

    /// <summary>
    /// Builds an array-filter condition using the stored identifier and the legacy raw representation.
    /// </summary>
    /// <param name="storedIdentifier">The stored BSON identifier.</param>
    /// <param name="rawValue">The raw identifier.</param>
    /// <param name="legacyIdentifier">The identifier as a referenced collection stored it before it was typed, when it is one.</param>
    /// <returns>The array-filter field condition.</returns>
    internal static BsonValue Condition(BsonValue storedIdentifier, object rawValue, BsonDocument? legacyIdentifier = null) => storedIdentifier is BsonDocument document
        ? new BsonDocument("$in", new BsonArray(Candidates(document, rawValue, legacyIdentifier)))
        : storedIdentifier;

    /// <summary>
    /// Gets a composite identifier as an <see cref="ExpandoObject"/>, which is what the converter turns into the stored member names.
    /// </summary>
    /// <param name="value">The composite identifier.</param>
    /// <returns>The identifier as an <see cref="ExpandoObject"/>.</returns>
    internal static ExpandoObject ToExpando(object value)
    {
        if (value is ExpandoObject expando)
        {
            return expando;
        }

        var converted = new ExpandoObject();
        var members = (IDictionary<string, object?>)converted;
        foreach (var (name, part) in (IDictionary<string, object?>)value)
        {
            members[name] = part;
        }

        return converted;
    }

    static FilterDefinition<BsonDocument> MatchingScalar(string field, BsonValue storedScalar, BsonValue raw) => storedScalar.Equals(raw)
        ? Builders<BsonDocument>.Filter.Eq(field, raw)
        : Builders<BsonDocument>.Filter.In(field, [storedScalar, raw]);

    /// <summary>
    /// Gets the identifiers a child may be stored as.
    /// </summary>
    /// <param name="stored">The identifier as the write path stores it.</param>
    /// <param name="rawValue">The raw identifier.</param>
    /// <param name="legacy">The identifier as a referenced collection stored it before it was typed, when it is one.</param>
    /// <returns>The candidate identifiers.</returns>
    /// <remarks>
    /// Size of each resulting $in: at most 120 orderings of the stored shape, plus - for a referenced collection only - at
    /// most 120 of the legacy shape (renamed, untyped), plus the raw form. A five-part key therefore gives up to
    /// 2 x 120 + 1 values per field, on up to two fields when the referenced identifier was renamed. An inline collection
    /// keeps up to 120 + 1 values on one field. Beyond the ordering cap only the canonical and supplied orders are used.
    /// </remarks>
    static IEnumerable<BsonDocument> Candidates(BsonDocument stored, object rawValue, BsonDocument? legacy)
    {
        IEnumerable<BsonDocument> orderings = CompositeKeyPermutations.ForChildIdentifier(stored);
        if (legacy is not null)
        {
            orderings = orderings.Concat(CompositeKeyPermutations.ForChildIdentifier(legacy)).Distinct();
        }

        return rawValue.ToBsonValue() is BsonDocument raw ? orderings.Append(raw).Distinct() : orderings;
    }
}
