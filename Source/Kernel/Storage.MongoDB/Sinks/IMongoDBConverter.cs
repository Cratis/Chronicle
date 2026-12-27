// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Defines a system that can convert to MongoDB from properties and values.
/// </summary>
public interface IMongoDBConverter
{
    /// <summary>
    /// Gets the <see cref="Concepts.ReadModels.TimeOfDayFormat"/> the read model stores times of day in.
    /// </summary>
    TimeOfDayFormat TimeOfDayFormat => TimeOfDayFormat.Date;

    /// <summary>
    /// Convert a <see cref="PropertyPath"/> and <see cref="ArrayIndexers"/> to a MongoDB property.
    /// </summary>
    /// <param name="propertyPath"><see cref="PropertyPath"/> to convert from.</param>
    /// <param name="arrayIndexers">Accompanying <see cref="ArrayIndexers"/> for indexing an array.</param>
    /// <returns>Converted <see cref="MongoDBProperty"/>.</returns>
    MongoDBProperty ToMongoDBProperty(PropertyPath propertyPath, ArrayIndexers arrayIndexers);

    /// <summary>
    /// Convert a <see cref="Key"/> to a <see cref="BsonValue"/>.
    /// </summary>
    /// <param name="key"><see cref="Key"/> to convert from.</param>
    /// <returns>Converted <see cref="BsonValue"/>.</returns>
    BsonValue ToBsonValue(Key key);

    /// <summary>
    /// Convert an object to a <see cref="BsonValue"/>.
    /// </summary>
    /// <param name="input">Input to convert.</param>
    /// <returns>Converted <see cref="BsonValue"/>.</returns>
    BsonValue ToBsonValue(object input);

    /// <summary>
    /// Convert an value within an object to a <see cref="BsonValue"/> based on its <see cref="PropertyPath"/>.
    /// </summary>
    /// <param name="input">Input object that holds the property.</param>
    /// <param name="property">The property to convert.</param>
    /// <returns>Converted <see cref="BsonValue"/>.</returns>
    BsonValue ToBsonValue(object? input, PropertyPath property);

    /// <summary>
    /// The value the write path stores for a child identifier at this path. A scalar identifier is only converted under a
    /// collection that is a reference to an array definition, which the engine does not convert it for.
    /// </summary>
    /// <param name="value">The identifier.</param>
    /// <param name="identifierPath">The path to the identifier in the read model.</param>
    /// <returns>The stored BSON representation.</returns>
    BsonValue ToStoredChildIdentifier(object value, PropertyPath identifierPath);

    /// <summary>
    /// Gets whether a child identifier path is under a collection that is a reference to an array definition.
    /// </summary>
    /// <param name="identifierPath">The path to the identifier in the read model.</param>
    /// <returns>True if the collection is a reference, otherwise false.</returns>
    /// <remarks>
    /// The engine converts a scalar identifier only for an inline collection, so under a reference it arrives as given.
    /// </remarks>
    bool IsReferencedChildPath(PropertyPath identifierPath);

    /// <summary>
    /// Convert an value within an object to a <see cref="BsonValue"/> based on its <see cref="JsonSchemaProperty"/>.
    /// </summary>
    /// <param name="input">Input object that holds the property.</param>
    /// <param name="schemaProperty">The property to convert.</param>
    /// <returns>Converted <see cref="BsonValue"/>.</returns>
    BsonValue ToBsonValue(object? input, JsonSchemaProperty schemaProperty);
}
