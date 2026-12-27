// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents the property and comparand a join filters its update on.
/// </summary>
/// <param name="Property">The MongoDB property to filter on.</param>
/// <param name="Value">The comparand, converted for the property.</param>
internal record JoinFilterTarget(string Property, BsonValue Value)
{
    /// <summary>
    /// Gets whether there is no comparand, in which case the join writes nothing.
    /// </summary>
    internal bool HasNoValue => Value is null or BsonNull;

    /// <summary>
    /// Create the target a root-level join filters on.
    /// </summary>
    /// <param name="converter">The <see cref="IMongoDBConverter"/> for the read model.</param>
    /// <param name="onProperty">The joined-on property.</param>
    /// <param name="value">The join value.</param>
    /// <param name="notConvertible">Called when the value cannot be converted for the property, so the raw value is compared.</param>
    /// <returns>The <see cref="JoinFilterTarget"/>.</returns>
    /// <remarks>
    /// The join write and the match decision of an unmatched-join fallback both use this, so they cannot disagree.
    /// </remarks>
    internal static JoinFilterTarget ForRoot(IMongoDBConverter converter, PropertyPath onProperty, object? value, Action notConvertible)
    {
        var (property, _) = converter.ToMongoDBProperty(onProperty, ArrayIndexers.NoIndexers);
        return new(property, ComparandFor(converter, value, onProperty, notConvertible));
    }

    /// <summary>
    /// Convert a join value to the comparand for a property.
    /// </summary>
    /// <param name="converter">The <see cref="IMongoDBConverter"/> for the read model.</param>
    /// <param name="value">The join value.</param>
    /// <param name="property">The property it is compared with.</param>
    /// <param name="notConvertible">Called when the value cannot be converted for the property, so the raw value is compared.</param>
    /// <returns>The comparand.</returns>
    internal static BsonValue ComparandFor(IMongoDBConverter converter, object? value, PropertyPath property, Action notConvertible)
    {
        try
        {
            return converter.ToBsonValue(value, property);
        }
        catch (Exception)
        {
            // The comparand is the join source's raw event source id, and the schema of the joined-on column
            // cannot always represent it — a Guid-formatted column against a key that is not a Guid is the
            // common shape, and the conversion raises a FormatException. Filtering on the unconverted value
            // matches nothing, which is exactly what this filter did before the conversion was introduced;
            // throwing instead would fail the write and freeze the partition permanently.
            notConvertible();
            return value.ToBsonValue(converter.TimeOfDayFormat);
        }
    }

    /// <summary>
    /// Create the equality filter on the target.
    /// </summary>
    /// <returns>The filter.</returns>
    internal FilterDefinition<BsonDocument> ToFilter() => Builders<BsonDocument>.Filter.Eq(Property, Value);

    /// <summary>
    /// Check a document the way MongoDB evaluates <see cref="ToFilter"/>.
    /// </summary>
    /// <param name="document">The document, as it is stored.</param>
    /// <returns>True when the filter selects the document; otherwise false.</returns>
    internal bool Matches(BsonDocument document) => Matches(document, Property.Split('.'), 0);

    bool Matches(BsonValue stored, string[] path, int index)
    {
        // Equality never crosses BSON types, apart from the numeric ones. An array matches on itself or on any element.
        if (index == path.Length)
        {
            return stored.CompareTo(Value) == 0 || (stored is BsonArray values && values.Any(value => value.CompareTo(Value) == 0));
        }

        return stored switch
        {
            BsonDocument document => document.TryGetValue(path[index], out var next) && Matches(next, path, index + 1),
            BsonArray items => items.OfType<BsonDocument>().Any(item => Matches(item, path, index)),
            _ => false
        };
    }
}
