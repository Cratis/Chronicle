// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Schemas;

/// <summary>
/// Extension methods for <see cref="JsonSchema"/>.
/// </summary>
public static class JsonSchemaExtensions
{
    const int MaxItemAliasDepth = 16;

    static readonly TypeFormats _typeFormats = new();

    /// <summary>
    /// Get all actual properties from a schema, including any inherited properties from inherited schemas.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to get from.</param>
    /// <returns>Collection of <see cref="JsonSchemaProperty"/>.</returns>
    public static IEnumerable<JsonSchemaProperty> GetFlattenedProperties(this JsonSchema schema) =>
        schema.FlattenedProperties;

    /// <summary>
    /// Gets a key that identifies what a schema describes, independent of the <see cref="JsonSchema"/> instance holding it.
    /// </summary>
    /// <remarks>
    /// Resolving a reference yields a new <see cref="JsonSchema"/> every time, so a walk over a recursive schema can never
    /// recognize one it has already visited by instance: it has to compare by key to stop.
    /// </remarks>
    /// <param name="schema"><see cref="JsonSchema"/> to get the key for.</param>
    /// <returns>A key that is equal for schemas that describe the same thing.</returns>
    public static string GetStructuralKey(this JsonSchema schema) =>
        schema.Node.ToJsonString();

    /// <summary>
    /// Gets the flattened properties of a schema keyed by their exact name. The dictionary is built once per
    /// schema, so it is cheap to ask for on every document converted.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to get from.</param>
    /// <returns>A read-only dictionary of properties by name; it must not be modified.</returns>
    public static IReadOnlyDictionary<string, JsonSchemaProperty> GetFlattenedPropertiesByExactName(this JsonSchema schema) =>
        schema.FlattenedPropertiesByExactName;

    /// <summary>
    /// Checks if the schema has a key property.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to check.</param>
    /// <returns>Whether there is a key property.</returns>
    public static bool HasKeyProperty(this JsonSchema schema) =>
        schema.Properties.ContainsKey("id") || schema.Properties.ContainsKey("Id");

    /// <summary>
    /// Gets the key property from the schema.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to get from.</param>
    /// <returns>The key <see cref="JsonSchemaProperty"/>.</returns>
    public static JsonSchemaProperty GetKeyProperty(this JsonSchema schema)
    {
        var idPropertyName = schema.Properties.ContainsKey("id") ? "id" : "Id";
        return schema.Properties[idPropertyName];
    }

    /// <summary>
    /// Gets the likely key property name from the schema based on property naming conventions (camel vs pascal) of existing properties.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to get from.</param>
    /// <returns>The likely key property name.</returns>
    public static string GetLikelyKeyPropertyName(this JsonSchema schema)
    {
        var properties = schema.GetFlattenedProperties().Select(_ => _.Name).ToList();
        if (properties.Count == 0)
        {
            return null!;
        }

        var camelCaseCount = properties.Count(name => char.IsLower(name[0]));
        var pascalCaseCount = properties.Count(name => char.IsUpper(name[0]));

        return camelCaseCount > pascalCaseCount ? "id" : "Id";
    }

    /// <summary>
    /// Get whether the schema describes a geospatial value.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to check.</param>
    /// <returns>True when the schema describes a geospatial value, false when it does not.</returns>
    /// <remarks>
    /// A geospatial value is an object on the wire — GeoJSON, a <c language="csharp">type</c> and a <c language="csharp">coordinates</c> pair — but it is
    /// not a container of schema-declared members. Chronicle stores and materializes it as one typed value, so the
    /// schema generator emits it as a leaf carrying only its <c language="csharp">format</c> and those wire members belong to the type's
    /// own converter. Anything walking a document against its schema has to stop at such a value rather than read its
    /// members as properties the schema failed to declare.
    /// <para>
    /// The answer is the presence of a complex format, the same positive signal the storage converters already use to
    /// decide a value is typed rather than decomposable. Deliberately not the absence of declared properties: a schema
    /// can declare nothing because its declaration could not be reached — an unresolved <c language="csharp">$ref</c>, a composition
    /// that flattened to nothing — and treating that as a typed value would silently skip members the schema does
    /// mean to describe.
    /// </para>
    /// </remarks>
    public static bool DescribesGeospatialValue(this JsonSchema schema) =>
        _typeFormats.IsComplexFormat(schema.Format) ||
        _typeFormats.IsComplexFormat(schema.ActualTypeSchema.Format);

    /// <summary>
    /// Gets the schema for a property within the schema hierarchy based on a <see cref="PropertyPath"/>.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to get from.</param>
    /// <param name="propertyPath"><see cref="PropertyPath"/> to get for.</param>
    /// <returns>The actual <see cref="JsonSchema"/>.</returns>
    public static JsonSchema GetSchemaForPropertyPath(this JsonSchema schema, PropertyPath propertyPath)
    {
        foreach (var segment in propertyPath.Segments)
        {
            var properties = schema.GetFlattenedProperties();
            var schemaProperty = properties.SingleOrDefault(_ => _.Name.Equals(segment.Value, StringComparison.OrdinalIgnoreCase));
            if (schemaProperty is not null)
            {
                schema = schemaProperty.GetSchemaToDescendInto(segment);
            }
        }

        return schema;
    }

    /// <summary>
    /// Gets the schema of the items of a collection property, whether the collection is declared inline or is a
    /// reference (directly, or as the non-null branch of a nullable anyOf/oneOf) to an array definition.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to get the item schema for.</param>
    /// <returns>The item <see cref="JsonSchema"/>, or null if the property is not a collection of items.</returns>
    public static JsonSchema? GetCollectionItemSchema(this JsonSchemaProperty schemaProperty)
    {
        if (schemaProperty.IsArray)
        {
            return schemaProperty.Item is null ? null : schemaProperty.Item.Reference ?? schemaProperty.Item;
        }

        var referenced = GetReferencedArray(schemaProperty, schemaProperty.ActualTypeSchema);
        return referenced?.Item is null ? null : FollowItemAliases(referenced.Item);
    }

    /// <summary>
    /// Gets whether a collection property is a reference to an array definition rather than declaring its items inline.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to check.</param>
    /// <returns>True if the property is a collection reached through a reference.</returns>
    public static bool IsReferencedCollection(this JsonSchemaProperty schemaProperty) =>
        !schemaProperty.IsArray && schemaProperty.GetCollectionItemSchema() is not null;

    /// <summary>
    /// Gets the <see cref="JsonSchemaProperty"/> within the schema hierarchy based on a <see cref="PropertyPath"/>.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to get from.</param>
    /// <param name="propertyPath"><see cref="PropertyPath"/> to get for.</param>
    /// <returns>The actual <see cref="JsonSchemaProperty"/>.</returns>
    public static JsonSchemaProperty? GetSchemaPropertyForPropertyPath(this JsonSchema schema, PropertyPath propertyPath)
    {
        var segments = propertyPath.Segments.ToArray();
        for (var segmentIndex = 0; segmentIndex < segments.Length; segmentIndex++)
        {
            var properties = schema.GetFlattenedProperties();
            var segment = segments[segmentIndex];

            var schemaProperty = properties.SingleOrDefault(_ => _.Name.Equals(segment.Value, StringComparison.OrdinalIgnoreCase));
            if (schemaProperty is not null)
            {
                if (segmentIndex == segments.Length - 1)
                {
                    return schemaProperty;
                }

                schema = schemaProperty.GetSchemaToDescendInto(segment);
            }
        }

        return null;
    }

    /// <summary>
    /// Gets the type for a <see cref="PropertyPath"/> resolved through the <see cref="JsonSchema"/>.
    /// </summary>
    /// <param name="schema"><see cref="JsonSchema"/> to find property from.</param>
    /// <param name="propertyPath"><see cref="PropertyPath"/> for the property.</param>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> holding known JSON schema type formats.</param>
    /// <returns>The actual type or null if its not a known property path within the schema.</returns>
    public static Type? GetTargetTypeForPropertyPath(this JsonSchema schema, PropertyPath propertyPath, ITypeFormats typeFormats)
    {
        var schemaProperty = schema.GetSchemaPropertyForPropertyPath(propertyPath);
        if (schemaProperty is not null)
        {
            return schemaProperty.GetTargetTypeForJsonSchemaProperty(typeFormats);
        }

        return null;
    }

    /// <summary>
    /// Gets the type for a <see cref="PropertyPath"/> resolved through the <see cref="JsonSchemaProperty"/>.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to find property from.</param>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> holding known JSON schema type formats.</param>
    /// <returns>The actual type or null if its not a known property path within the schema.</returns>
    public static Type? GetTargetTypeForJsonSchemaProperty(this JsonSchemaProperty schemaProperty, ITypeFormats typeFormats)
    {
        if (!string.IsNullOrEmpty(schemaProperty.Format) && typeFormats.IsKnown(schemaProperty.Format))
        {
            return typeFormats.GetTypeForFormat(schemaProperty.Format);
        }

        var type = schemaProperty.Type;
        if (type == JsonObjectType.None && schemaProperty.HasReference)
        {
            var oneOfType = schemaProperty.HasOneOfSchemaReference
                ? schemaProperty.OneOf[0].Reference?.Type ?? JsonObjectType.None
                : JsonObjectType.None;
            type = schemaProperty.Reference?.Type ?? oneOfType;
        }

        if (type.HasFlag(JsonObjectType.Null))
        {
            type ^= JsonObjectType.Null;
        }

        return type switch
        {
            JsonObjectType.String => typeof(string),
            JsonObjectType.Boolean => typeof(bool),
            JsonObjectType.Integer => typeof(int),
            JsonObjectType.Number => typeof(double),
            _ => null
        };
    }

    /// <summary>
    /// Get whether a <see cref="JsonSchemaProperty"/> declares a default value in its schema.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to check.</param>
    /// <returns>True if it declares a default, false if not.</returns>
    public static bool DeclaresDefault(this JsonSchemaProperty schemaProperty) => schemaProperty.TryGetDeclaredDefault(out _);

    /// <summary>
    /// Get the default value a <see cref="JsonSchemaProperty"/> declares in its schema.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to read.</param>
    /// <param name="declared">The declared default, which may be a JSON null.</param>
    /// <returns>True if it declares a default, false if not.</returns>
    public static bool TryGetDeclaredDefault(this JsonSchemaProperty schemaProperty, out JsonNode? declared) =>
        schemaProperty.Node.TryGetPropertyValue("default", out declared) ||
        schemaProperty.ActualSchema.Node.TryGetPropertyValue("default", out declared);

    /// <summary>
    /// Get the default value for a <see cref="JsonSchemaProperty"/>.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to get default value for.</param>
    /// <param name="typeFormats"><see cref="ITypeFormats"/> holding known JSON schema type formats.</param>
    /// <returns>The default value.</returns>
    /// <remarks>
    /// The default is what an unset property materializes as when a document is round-tripped through its schema,
    /// so it must be a value the property itself allows. A property that declares its members - an enum - allows
    /// only those, and a type default outside that set is a value the read model's own registered schema forbids.
    /// Writing one leaves a reader with two bad choices: refuse it, and take a whole observable query down rather
    /// than one row, or round it off to something that reads like a deliberate answer.
    /// </remarks>
    public static object? GetDefaultValue(this JsonSchemaProperty schemaProperty, ITypeFormats typeFormats)
    {
        if (!schemaProperty.TryGetDeclaredDefault(out var declared))
        {
            return schemaProperty.GetTypeDefaultValue(typeFormats);
        }

        if (declared is not JsonValue scalar)
        {
            return UnknownValueConverter.ToClrType(declared);
        }

        var format = ConverterSchemas.FormatOf(schemaProperty);
        return typeFormats.IsKnown(format)
            ? SchemaScalarConverter.FromFormattedJsonValue(scalar, typeFormats.GetTypeForFormat(format))
            : SchemaScalarConverter.FromJsonValue(scalar, schemaProperty);
    }

    /// <summary>
    /// Get whether or not the property is nullable.
    /// </summary>
    /// <param name="schemaProperty"><see cref="JsonSchemaProperty"/> to check.</param>
    /// <returns>True if it is, false if not.</returns>
    /// <remarks>
    /// Nullability is expressed two ways and a property carries whichever fits it. A formatted type - a date, a
    /// decimal - marks it with a trailing <c language="csharp">?</c> on the format. A type with no format - an enum, a boolean -
    /// has nowhere to put the marker and declares <c language="csharp">"null"</c> in its type instead. Testing only the format
    /// suffix therefore read every nullable enum and every nullable flag as non-nullable, and the round trip
    /// materialized a type default for a property whose whole point was that it might not have one.
    /// </remarks>
    public static bool IsNullable(this JsonSchemaProperty schemaProperty) =>
        (schemaProperty.Format?.EndsWith('?') ?? false) ||
        schemaProperty.Type.HasFlag(JsonObjectType.Null);

    /// <summary>
    /// Determines whether two schemas are equal once nullability markers are ignored — a trailing <c language="csharp">?</c>
    /// appended to a <c language="csharp">format</c> value to signal a nullable type. The marker only refines how an unset value
    /// materializes (null rather than a type-default sentinel) and does not change the data shape, so a
    /// marker-only difference must not be treated as a breaking schema change — for example when comparing a
    /// stored event schema against a newly generated one after a Chronicle upgrade.
    /// </summary>
    /// <param name="schema">The <see cref="JsonSchema"/> to compare.</param>
    /// <param name="other">The <see cref="JsonSchema"/> to compare against.</param>
    /// <returns><see langword="true"/> when the schemas are equal ignoring nullability markers; otherwise <see langword="false"/>.</returns>
    public static bool EqualsIgnoringNullableFormatMarkers(this JsonSchema schema, JsonSchema other) =>
        WithoutNullableFormatMarkers(schema.ToJson()) == WithoutNullableFormatMarkers(other.ToJson());

    /// <summary>
    /// Returns the type default without applying any declared schema default.
    /// </summary>
    /// <param name="schemaProperty">The property schema.</param>
    /// <param name="typeFormats">The known type formats.</param>
    /// <returns>The type default, if supported by the declaration.</returns>
    internal static object? GetTypeDefaultValue(this JsonSchemaProperty schemaProperty, ITypeFormats typeFormats)
    {
        if (schemaProperty.IsNullable())
        {
            return null;
        }

        var type = schemaProperty.GetTargetTypeForJsonSchemaProperty(typeFormats);

        if (type is not null && (type.IsPrimitive || !type.IsByRef) &&
                type != typeof(string) &&
                type != typeof(object))
        {
            try
            {
                var defaultValue = Activator.CreateInstance(type);
                return IsDeclaredMember(schemaProperty, defaultValue) ? defaultValue : null;
            }
            catch
            {
                return null;
            }
        }

        return null;
    }

    static string WithoutNullableFormatMarkers(string schemaJson)
    {
        var node = JsonNode.Parse(schemaJson);
        JsonSchemaCompatibilityExtensions.StripNullableFormatMarkers(node);
        return node?.ToJsonString() ?? schemaJson;
    }

    static bool IsDeclaredMember(JsonSchemaProperty schemaProperty, object? value)
    {
        if (schemaProperty.Enumeration.Count == 0 || value is null)
        {
            return true;
        }

        var asLong = Convert.ToInt64(value, CultureInfo.InvariantCulture);
        return schemaProperty.Enumeration.Any(member => member is not null && Convert.ToInt64(member, CultureInfo.InvariantCulture) == asLong);
    }

    static JsonSchema GetSchemaToDescendInto(this JsonSchemaProperty schemaProperty, IPropertyPathSegment segment)
    {
        if (schemaProperty.IsArray)
        {
            return schemaProperty.Item!.Reference ?? schemaProperty.Item;
        }

        var actual = schemaProperty.ActualTypeSchema;

        // A property that references an array (#/definitions/... or #/properties/...), directly or as the single
        // non-null branch of a nullable anyOf/oneOf, continues into the item schema of the array it points to,
        // just as a property declaring the array inline does. A schema that is an array or an object is only
        // entered through its item when the path indexes it.
        var referenced = GetReferencedArray(schemaProperty, actual);
        if (referenced is { Item: not null } &&
            (segment is ArrayProperty || (referenced.Type & ~JsonObjectType.Null) == JsonObjectType.Array))
        {
            return FollowItemAliases(referenced.Item);
        }

        return actual;
    }

    static JsonSchema? GetReferencedArray(JsonSchemaProperty schemaProperty, JsonSchema actual)
    {
        var referenced = schemaProperty.HasReference ? actual : GetNullableReferenceBranch(schemaProperty);
        return referenced is { IsArray: true } ? referenced : null;
    }

    static JsonSchema? GetNullableReferenceBranch(JsonSchema schema)
    {
        foreach (var branches in new[] { schema.AnyOf, schema.OneOf })
        {
            var nonNull = branches
                .Where(branch => branch.Type != JsonObjectType.Null &&
                    !(branch.HasReference && branch.Reference?.Type == JsonObjectType.Null))
                .ToArray();
            if (nonNull.Length == 1 && nonNull[0].HasReference)
            {
                return nonNull[0].ReferenceChain[^1];
            }
        }

        return null;
    }

    static JsonSchema FollowItemAliases(JsonSchema item)
    {
        // Bounded so that an alias cycle cannot loop; the terminal item keeps its own composition.
        for (var depth = 0; depth < MaxItemAliasDepth && item.HasReference && item.Reference is { } target; depth++)
        {
            item = target;
        }

        return item;
    }
}
