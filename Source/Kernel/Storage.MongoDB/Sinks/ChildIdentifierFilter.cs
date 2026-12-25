// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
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
    /// Builds an identifier predicate relative to a child element, preferring its stored field over its legacy field.
    /// </summary>
    /// <param name="field">The MongoDB field.</param>
    /// <param name="value">The raw identifier.</param>
    /// <param name="converter">The converter for the read model.</param>
    /// <param name="identifierPath">The schema path of the identifier.</param>
    /// <returns>The identifier predicate.</returns>
    internal static FilterDefinition<BsonDocument> Matching(string field, object value, IMongoDBConverter converter, PropertyPath identifierPath) =>
        Matching(field, value, converter, identifierPath, true);

    /// <summary>
    /// Builds a root document predicate, checking the legacy alias and the absence of the stored field on the same child.
    /// </summary>
    /// <param name="field">The dotted MongoDB path from the document root.</param>
    /// <param name="value">The raw identifier.</param>
    /// <param name="converter">The converter for the read model.</param>
    /// <param name="identifierPath">The schema path of the identifier.</param>
    /// <returns>The root document predicate.</returns>
    internal static FilterDefinition<BsonDocument> MatchingInRoot(string field, object value, IMongoDBConverter converter, PropertyPath identifierPath)
    {
        if (RawField(field, identifierPath) != field && converter.IsReferencedChildPath(identifierPath))
        {
            var arrayDepth = Array.FindLastIndex(identifierPath.Segments.ToArray(), segment => segment is ArrayProperty) + 1;
            var segments = field.Split('.');
            if (arrayDepth > 0 && arrayDepth < segments.Length)
            {
                var arrayField = string.Join('.', segments[..arrayDepth]);
                var elementField = string.Join('.', segments[arrayDepth..]);
                return Builders<BsonDocument>.Filter.ElemMatch(arrayField, Matching(elementField, value, converter, identifierPath));
            }

            // The child cannot be located from the path, so the absence of the stored field cannot be checked on the same child.
            // Match either field, as before the guard: missing a legacy child is worse than the theoretical child holding both.
            return Matching(field, value, converter, identifierPath, false);
        }

        return Matching(field, value, converter, identifierPath);
    }

    /// <summary>
    /// Builds a predicate with a legacy alternative only when the stored field is absent.
    /// </summary>
    /// <param name="fields">The stored and legacy fields, which are the same when there is no alias.</param>
    /// <param name="condition">The identifier condition.</param>
    /// <param name="rawValue">The incoming identifier, for additional raw composite orderings on the legacy field.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>The element predicate.</returns>
    internal static BsonDocument OnFields((string Stored, string Raw) fields, BsonValue condition, object? rawValue = null, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date) =>
        OnFields(fields, condition, rawValue, true, timeOfDayFormat);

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
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>The array-filter field condition.</returns>
    internal static BsonValue ScalarCondition(BsonValue storedIdentifier, object rawValue, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date)
    {
        var raw = rawValue.ToBsonValue(timeOfDayFormat);
        return storedIdentifier.Equals(raw) ? storedIdentifier : new BsonDocument("$in", new BsonArray([storedIdentifier, raw]));
    }

    /// <summary>
    /// Builds an array-filter condition using the stored identifier and the legacy raw representation.
    /// </summary>
    /// <param name="storedIdentifier">The stored BSON identifier.</param>
    /// <param name="rawValue">The raw identifier.</param>
    /// <param name="legacyIdentifier">The identifier as a referenced collection stored it before it was typed, when it is one.</param>
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>The array-filter field condition.</returns>
    internal static BsonValue Condition(BsonValue storedIdentifier, object rawValue, BsonDocument? legacyIdentifier = null, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date) => storedIdentifier is BsonDocument document
        ? new BsonDocument("$in", new BsonArray(Candidates(document, rawValue, legacyIdentifier, timeOfDayFormat)))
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

    static FilterDefinition<BsonDocument> Matching(string field, object value, IMongoDBConverter converter, PropertyPath identifierPath, bool storedMustBeAbsent)
    {
        if (IsComposite(value))
        {
            return MatchingComposite(field, value, converter, identifierPath, storedMustBeAbsent);
        }

        if (!converter.IsReferencedChildPath(identifierPath))
        {
            return Builders<BsonDocument>.Filter.Eq(field, value.ToBsonValue(converter.TimeOfDayFormat));
        }

        return OnFields((field, RawField(field, identifierPath)), ScalarCondition(converter.ToStoredChildIdentifier(value, identifierPath), value, converter.TimeOfDayFormat), null, storedMustBeAbsent, converter.TimeOfDayFormat);
    }

    static BsonDocument OnFields((string Stored, string Raw) fields, BsonValue condition, object? rawValue, bool storedMustBeAbsent, TimeOfDayFormat timeOfDayFormat)
    {
        var withRawOrderings = rawValue is not null && IsComposite(rawValue) ? WithRawOrderings(condition, rawValue.ToBsonValue(timeOfDayFormat)) : condition;
        if (fields.Stored == fields.Raw)
        {
            // The field was never renamed, so the raw shape lives in the same field: try it in every bounded part order too.
            return new BsonDocument(fields.Stored, withRawOrderings);
        }

        var stored = new BsonDocument(fields.Stored, condition);
        var legacyCondition = withRawOrderings;
        var legacy = storedMustBeAbsent
            ? new BsonDocument { [fields.Stored] = new BsonDocument("$exists", false), [fields.Raw] = legacyCondition }
            : new BsonDocument(fields.Raw, legacyCondition);
        return new BsonDocument("$or", new BsonArray { stored, legacy });
    }

    static FilterDefinition<BsonDocument> MatchingComposite(string field, object value, IMongoDBConverter converter, PropertyPath identifierPath, bool storedMustBeAbsent)
    {
        if (converter.ToStoredChildIdentifier(value, identifierPath) is not BsonDocument stored)
        {
            return Builders<BsonDocument>.Filter.Eq(field, value.ToBsonValue(converter.TimeOfDayFormat));
        }

        var referenced = converter.IsReferencedChildPath(identifierPath);
        var legacy = referenced ? converter.ToBsonValue(ToExpando(value)) as BsonDocument : null;
        var rawField = referenced ? RawField(field, identifierPath) : field;
        return OnFields((field, rawField), Condition(stored, value, legacy, converter.TimeOfDayFormat), value, storedMustBeAbsent, converter.TimeOfDayFormat);
    }

    static BsonValue WithRawOrderings(BsonValue condition, BsonValue raw)
    {
        if (raw is not BsonDocument document)
        {
            return condition;
        }

        return condition is BsonDocument predicate && predicate.TryGetValue("$in", out var candidates)
            ? new BsonDocument("$in", new BsonArray(candidates.AsBsonArray.Concat(CompositeKeyPermutations.ForChildIdentifier(document)).Distinct()))
            : condition;
    }

    /// <summary>
    /// Gets the identifiers a child may be stored as.
    /// </summary>
    /// <param name="stored">The identifier as the write path stores it.</param>
    /// <param name="rawValue">The raw identifier.</param>
    /// <param name="legacy">The identifier as a referenced collection stored it before it was typed, when it is one.</param>
    /// <param name="timeOfDayFormat">How times of day are stored.</param>
    /// <returns>The candidate identifiers.</returns>
    /// <remarks>
    /// Up to 120 stored orderings, up to 120 renamed legacy orderings for referenced collections, plus the raw form.
    /// The separate legacy field also permutes the raw form for up to 360 values on that field. Beyond each ordering cap
    /// only the canonical and supplied orders are used.
    /// </remarks>
    static IEnumerable<BsonDocument> Candidates(BsonDocument stored, object rawValue, BsonDocument? legacy, TimeOfDayFormat timeOfDayFormat)
    {
        IEnumerable<BsonDocument> orderings = CompositeKeyPermutations.ForChildIdentifier(stored);
        if (legacy is not null)
        {
            orderings = orderings.Concat(CompositeKeyPermutations.ForChildIdentifier(legacy));
        }

        return (rawValue.ToBsonValue(timeOfDayFormat) is BsonDocument raw ? orderings.Append(raw) : orderings).Distinct();
    }
}
