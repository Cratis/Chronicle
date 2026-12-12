// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Text;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.Sinks;
using Cratis.Strings;
using Microsoft.Extensions.Logging;
using MongoDB.Bson;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Represents an implementation of <see cref="IMongoDBConverter"/>.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="MongoDBConverter"/> class.
/// </remarks>
/// <param name="expandoObjectConverter"><see cref="IExpandoObjectConverter"/> to convert between <see cref="ExpandoObject"/> to <see cref="BsonDocument"/>.</param>
/// <param name="typeFormats">The <see cref="ITypeFormats"/> for looking up actual types.</param>
/// <param name="readModel"><see cref="ReadModelDefinition"/> the converter is for.</param>
/// <param name="logger">The <see cref="ILogger{TCategoryName}"/> for logging.</param>
public class MongoDBConverter(
    IExpandoObjectConverter expandoObjectConverter,
    ITypeFormats typeFormats,
    ReadModelDefinition readModel,
    ILogger<MongoDBConverter> logger) : IMongoDBConverter
{
    /// <inheritdoc/>
    public MongoDBProperty ToMongoDBProperty(PropertyPath propertyPath, ArrayIndexers arrayIndexers)
    {
        var arrayFilters = new ArrayFilters();
        var propertyBuilder = new StringBuilder();
        var currentPropertyPath = new PropertyPath(string.Empty);

        foreach (var segment in propertyPath.Segments)
        {
            if (propertyBuilder.Length > 0)
            {
                propertyBuilder.Append('.');
            }

            currentPropertyPath += segment;
            switch (segment)
            {
                case PropertyName:
                    {
                        var propertyName = segment.Value.ToMongoDBPropertyName();
                        propertyBuilder.Append(propertyName);
                    }
                    break;

                case ArrayProperty:
                    {
                        var collectionIdentifier = currentPropertyPath.LastSegment.Value.ToCamelCase();
                        if (arrayIndexers.HasFor(currentPropertyPath))
                        {
                            var arrayIndexer = arrayIndexers.GetFor(currentPropertyPath);
                            var arrayPropertyName = segment.Value.ToMongoDBPropertyName();
                            propertyBuilder.AppendFormat("{0}.$[{1}]", arrayPropertyName, collectionIdentifier);
                            var identifierPropertyName = arrayIndexer.IdentifierProperty.ToMongoDB();
                            var identifierPath = currentPropertyPath + arrayIndexer.IdentifierProperty;
                            var identifierBsonValue = ToBsonValueForArrayIndexer(arrayIndexer.Identifier, identifierPath);
                            if (ChildIdentifierFilter.IsComposite(arrayIndexer.Identifier))
                            {
                                var legacyIdentifier = IsReferencedChildPath(identifierPath)
                                    ? ToBsonValue(ChildIdentifierFilter.ToExpando(arrayIndexer.Identifier)) as BsonDocument
                                    : null;
                                identifierBsonValue = ChildIdentifierFilter.Condition(identifierBsonValue, arrayIndexer.Identifier, legacyIdentifier);
                            }
                            else if (IsReferencedChildPath(identifierPath))
                            {
                                identifierBsonValue = ChildIdentifierFilter.ScalarCondition(identifierBsonValue, arrayIndexer.Identifier);
                            }
                            var filterDocument = new BsonDocument { [$"{collectionIdentifier}.{identifierPropertyName}"] = identifierBsonValue };
                            arrayFilters.Add(new BsonDocumentArrayFilterDefinition<BsonDocument>(filterDocument));
                        }
                        else
                        {
                            var arrayPropertyName = segment.Value.ToMongoDBPropertyName();
                            propertyBuilder.Append(arrayPropertyName);
                        }
                    }
                    break;
            }
        }

        var property = propertyBuilder.ToString();
        return new(property, arrayFilters);
    }

    /// <inheritdoc/>
    public BsonValue ToBsonValue(Key key)
    {
        if (key.Value is null)
        {
            throw new ReadModelKeyHasNoValue(readModel.Identifier);
        }

        // A flat composite key has no key property to look up: the id is the document of its parts, in part name order, each converted using the root property it identifies.
        if (key is FlatCompositeKey flat)
        {
            var id = new BsonDocument();
            foreach (var (part, value) in flat.Parts.OrderBy(part => part.Key, StringComparer.Ordinal))
            {
                id[part] = ToBsonValue(value, new PropertyPath(part));
            }

            return id;
        }

        var schema = readModel.GetSchemaForLatestGeneration();
        var idPropertyName = schema.HasKeyProperty() ? schema.GetKeyProperty().Name : schema.GetLikelyKeyPropertyName();

        if (string.IsNullOrWhiteSpace(idPropertyName))
        {
            return new BsonString(key.Value.ToString() ?? string.Empty);
        }

        var bsonValue = key.Value is ExpandoObject
            ? expandoObjectConverter.ToBsonDocument((key.Value as ExpandoObject)!, schema.GetSchemaForPropertyPath(idPropertyName))
            : ToBsonValue(key.Value, idPropertyName);

        // If the schema does not have the Id property, we assume it is the event source identifier, which is of type string.
        return bsonValue == BsonNull.Value ? new BsonString(key.Value.ToString() ?? string.Empty) : bsonValue;
    }

    /// <inheritdoc/>
    public BsonValue ToBsonValue(object input)
    {
        if (input is null) return BsonNull.Value;

        if (input is ExpandoObject expandoObject)
        {
            var expandoObjectAsDictionary = expandoObject as IDictionary<string, object>;
            var document = new BsonDocument();

            foreach (var kvp in expandoObjectAsDictionary)
            {
                document[kvp.Key.ToMongoDBPropertyName()] = ToBsonValue(kvp.Value);
            }

            return document;
        }

        var bsonValue = input.ToBsonValue();
        if (bsonValue == BsonNull.Value && input is IEnumerable enumerable)
        {
            var array = new BsonArray();

            foreach (var item in enumerable)
            {
                array.Add(ToBsonValue(item));
            }

            return array;
        }

        return bsonValue;
    }

    /// <inheritdoc/>
    public BsonValue ToBsonValue(object? input, PropertyPath property)
    {
        var schemaProperty = ReferencedSchemaPaths.PropertyFor(readModel.GetSchemaForLatestGeneration(), property, out _);
        return schemaProperty is not null ? ToBsonValue(input, schemaProperty) : ToBsonValue(input!);
    }

    /// <inheritdoc/>
    public bool IsReferencedChildPath(PropertyPath identifierPath)
    {
        ReferencedSchemaPaths.PropertyFor(readModel.GetSchemaForLatestGeneration(), identifierPath, out var throughReference);
        return throughReference;
    }

    /// <inheritdoc/>
    public BsonValue ToStoredChildIdentifier(object value, PropertyPath identifierPath)
    {
        if (value is IDictionary<string, object?> parts and not ExpandoObject)
        {
            var expando = new ExpandoObject();
            var members = (IDictionary<string, object?>)expando;
            foreach (var (name, part) in parts)
            {
                members.Add(name, part);
            }

            value = expando;
        }

        try
        {
            return ToBsonValue(value, identifierPath);
        }
        catch (Exception)
        {
            logger.CompositeChildKeyNotConvertible(readModel.Identifier, identifierPath);
            return ToBsonValue(value);
        }
    }

    /// <inheritdoc/>
    public BsonValue ToBsonValue(object? input, JsonSchemaProperty schemaProperty)
    {
        if (input is null) return BsonNull.Value;

        if (typeFormats.IsKnown(schemaProperty.Format!))
        {
            var targetType = typeFormats.GetTypeForFormat(schemaProperty.Format!);
            try
            {
                return input.ToBsonValue(targetType);
            }
            catch (Exception)
            {
                // The schema's declared format (e.g. "guid") does not always match the actual value - a
                // ConceptAs<string> key resolved through a schema that reports "guid" is the common shape
                // (see #3844), and the conversion raises a FormatException. Falling back to the untyped
                // BSON representation keeps the value queryable under its real shape instead of freezing
                // the partition with "Unrecognized Guid format."
                logger.KeyNotConvertible(readModel.Identifier, schemaProperty.Name);
                return input.ToBsonValue();
            }
        }

        if (input is ExpandoObject expandoObject)
        {
            return expandoObjectConverter.ToBsonDocument(expandoObject, schemaProperty.ActualTypeSchema);
        }

        if (IsListOfChildDocuments(input, schemaProperty, out var children))
        {
            return ToChildDocuments(children, schemaProperty);
        }

        var bsonValue = input.ToBsonValue();
        if (bsonValue != BsonNull.Value)
        {
            return bsonValue;
        }

        if (input is IEnumerable enumerable)
        {
            var items = new List<BsonValue>();
            foreach (var item in enumerable)
            {
                if (item is ExpandoObject itemAsExpandoObject)
                {
                    items.Add(expandoObjectConverter.ToBsonDocument(itemAsExpandoObject, schemaProperty.Item!));
                }
                else
                {
                    items.Add(ToBsonValue(item, schemaProperty));
                }
            }
            return new BsonArray(items);
        }

        var value = input.ToBsonValueBasedOnSchemaPropertyType(schemaProperty);
        return value == BsonNull.Value ? BsonNull.Value : value;
    }

    /// <summary>
    /// Checks whether a value is a whole child collection, as a projection replacing the list through a property change
    /// writes it.
    /// </summary>
    /// <param name="input">The value to check.</param>
    /// <param name="schemaProperty">The schema of the property the value is written to.</param>
    /// <param name="children">The children, when the value is a child collection.</param>
    /// <returns>True if the value is a list holding child documents.</returns>
    /// <remarks>
    /// Such a list must be stored in the shape adding each child stores it in: id renamed to _id and values typed by
    /// the item schema. Otherwise the children are written raw, and later lookups, updates and removals keyed on the
    /// stored shape miss them. Lists of scalars keep their existing representation. A collection that is a reference to
    /// an array definition is a list of child documents like an inline one, through the item schema of the definition.
    /// </remarks>
    static bool IsListOfChildDocuments(object input, JsonSchemaProperty schemaProperty, out IEnumerable children)
    {
        children = (input as IEnumerable)!;
        return input is not (string or IDictionary<string, object?>) and IEnumerable &&
            ReferencedSchemaPaths.ItemSchemaOf(schemaProperty) is not null &&
            children.Cast<object?>().Any(_ => _ is ExpandoObject);
    }

    BsonArray ToChildDocuments(IEnumerable children, JsonSchemaProperty schemaProperty)
    {
        // The same item schema adding a child converts it with (ExpandoObjectConverter), so both writes agree.
        var itemSchema = ReferencedSchemaPaths.ItemSchemaOf(schemaProperty)!;
        var declaresIdentifier = itemSchema.GetFlattenedPropertiesByExactName().Keys.Any(_ => _.Equals("id", StringComparison.OrdinalIgnoreCase));
        var array = new BsonArray();
        foreach (var child in children)
        {
            array.Add(child switch
            {
                // Reading renames _id back only when the item schema declares an identifier. Without one, a
                // converted child would come back with _id where it was written - and read - as id until now.
                ExpandoObject document when !declaresIdentifier && ((IDictionary<string, object?>)document).ContainsKey("id") => document.ToBsonValue(),
                ExpandoObject document => ToChildDocument(document, itemSchema, schemaProperty.Name),
                _ => child.ToBsonValue()
            });
        }

        return array;
    }

    BsonValue ToChildDocument(ExpandoObject document, JsonSchema itemSchema, string property)
    {
        try
        {
            return expandoObjectConverter.ToBsonDocument(document, itemSchema);
        }
        catch (Exception)
        {
            // Before whole child collections were converted they were stored untyped, so a value its schema
            // cannot represent (see #3844) was written as is. Keep writing such a child untyped rather than
            // failing the write and freezing the partition.
            logger.KeyNotConvertible(readModel.Identifier, property);
            return document.ToBsonValue();
        }
    }

    BsonValue ToBsonValueForArrayIndexer(object? input, PropertyPath property)
    {
        var schemaProperty = ReferencedSchemaPaths.PropertyFor(readModel.GetSchemaForLatestGeneration(), property, out _);
        return schemaProperty is null ? ToBsonValue(input!) : ToBsonValue(input, schemaProperty);
    }
}
