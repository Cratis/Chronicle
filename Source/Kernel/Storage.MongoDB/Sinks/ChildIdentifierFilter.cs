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
    /// Builds an equality predicate over one child identifier field.
    /// </summary>
    /// <param name="field">The MongoDB field.</param>
    /// <param name="value">The raw identifier.</param>
    /// <param name="converter">The converter for the read model.</param>
    /// <param name="identifierPath">The schema path of the identifier.</param>
    /// <returns>The identifier predicate.</returns>
    internal static FilterDefinition<BsonDocument> Matching(string field, object value, IMongoDBConverter converter, PropertyPath identifierPath)
    {
        if (IsComposite(value) && converter.ToStoredChildIdentifier(value, identifierPath) is BsonDocument stored)
        {
            var legacy = converter.IsReferencedChildPath(identifierPath) ? converter.ToBsonValue(ToExpando(value)) as BsonDocument : null;
            return Builders<BsonDocument>.Filter.In(field, Candidates(stored, value, legacy));
        }

        var raw = value.ToBsonValue();
        if (!IsComposite(value) && converter.IsReferencedChildPath(identifierPath))
        {
            var storedScalar = ToStoredScalar(value, converter, identifierPath);
            return storedScalar.Equals(raw)
                ? Builders<BsonDocument>.Filter.Eq(field, raw)
                : Builders<BsonDocument>.Filter.In(field, [storedScalar, raw]);
        }

        return Builders<BsonDocument>.Filter.Eq(field, raw);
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

    static BsonValue ToStoredScalar(object value, IMongoDBConverter converter, PropertyPath identifierPath)
    {
        try
        {
            return converter.ToBsonValue(value, identifierPath);
        }
        catch (Exception)
        {
            return value.ToBsonValue();
        }
    }

    /// <summary>
    /// Gets the identifiers a child may be stored as.
    /// </summary>
    /// <param name="stored">The identifier as the write path stores it.</param>
    /// <param name="rawValue">The raw identifier.</param>
    /// <param name="legacy">The identifier as a referenced collection stored it before it was typed, when it is one.</param>
    /// <returns>The candidate identifiers.</returns>
    /// <remarks>
    /// Size of the resulting $in: at most 120 orderings of the stored shape, plus - for a referenced collection only - at
    /// most 120 of the legacy shape (renamed, untyped), plus the raw form. A five-part key therefore gives about
    /// 2 x 120 + 1 values; an inline collection keeps 120 + 1. Beyond the ordering cap only the canonical and supplied
    /// orders are used.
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
