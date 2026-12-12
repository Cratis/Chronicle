// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Resolves schema paths the way <see cref="JsonSchemaExtensions.GetSchemaForPropertyPath"/> and
/// <see cref="JsonSchemaExtensions.GetSchemaPropertyForPropertyPath"/> do, and additionally through a child collection
/// that is a reference to an array definition.
/// </summary>
/// <remarks>
/// A property that is a reference has no type of its own, so the shared helpers take the definition it points to,
/// which is the array and declares no properties; every segment below it then resolves to nothing. Here that array is
/// entered through its item schema, which is what the read side and adding a child already do. A path that never meets
/// such a collection resolves to the same schema as the shared helpers.
/// </remarks>
internal static class ReferencedSchemaPaths
{
    /// <summary>
    /// Gets the schema of the items of a collection property, whether the collection is declared inline or is a reference to an array definition.
    /// </summary>
    /// <param name="property">The collection property.</param>
    /// <returns>The item schema, or null if the property is not a collection of items.</returns>
    internal static JsonSchema? ItemSchemaOf(JsonSchemaProperty property)
    {
        if (property.IsArray)
        {
            return property.Item is null ? null : property.Item.Reference ?? property.Item;
        }

        var resolved = property.ActualTypeSchema;
        return IsReference(property) && resolved.Type.HasFlag(JsonObjectType.Array) && resolved.Item is not null
            ? resolved.Item.Reference ?? resolved.Item
            : null;
    }

    /// <summary>
    /// Gets the schema for a path, entering the items of a referenced collection.
    /// </summary>
    /// <param name="root">The schema the path starts at.</param>
    /// <param name="propertyPath">The path to resolve.</param>
    /// <returns>The schema the path ends at.</returns>
    internal static JsonSchema SchemaFor(JsonSchema root, PropertyPath propertyPath) => SchemaFor(root, propertyPath, out _);

    /// <summary>
    /// Gets the schema for a path, entering the items of a referenced collection.
    /// </summary>
    /// <param name="root">The schema the path starts at.</param>
    /// <param name="propertyPath">The path to resolve.</param>
    /// <param name="throughReference">Whether resolving the path entered a collection that is a reference.</param>
    /// <returns>The schema the path ends at.</returns>
    internal static JsonSchema SchemaFor(JsonSchema root, PropertyPath propertyPath, out bool throughReference)
    {
        throughReference = false;
        var schema = root;
        foreach (var segment in propertyPath.Segments)
        {
            var schemaProperty = FindProperty(schema, segment);
            if (schemaProperty is not null)
            {
                schema = Descend(schemaProperty, out var entered);
                throughReference |= entered;
            }
        }

        return schema;
    }

    /// <summary>
    /// Gets the property a path ends at, entering the items of a referenced collection.
    /// </summary>
    /// <param name="root">The schema the path starts at.</param>
    /// <param name="propertyPath">The path to resolve.</param>
    /// <param name="throughReference">Whether resolving the path entered a collection that is a reference.</param>
    /// <returns>The property, or null if the path does not resolve.</returns>
    internal static JsonSchemaProperty? PropertyFor(JsonSchema root, PropertyPath propertyPath, out bool throughReference)
    {
        throughReference = false;
        var schema = root;
        var segments = propertyPath.Segments.ToArray();
        for (var segmentIndex = 0; segmentIndex < segments.Length; segmentIndex++)
        {
            var schemaProperty = FindProperty(schema, segments[segmentIndex]);
            if (schemaProperty is null)
            {
                continue;
            }

            if (segmentIndex == segments.Length - 1)
            {
                return schemaProperty;
            }

            schema = Descend(schemaProperty, out var entered);
            throughReference |= entered;
        }

        return null;
    }

    /// <summary>
    /// Whether a schema is, or is composed of, a reference to an array definition. A nullable collection that declares its
    /// items inline resolves to an array as well, but is not one - the reference beside it is to null: the shared helpers
    /// have never entered it and so neither does this.
    /// </summary>
    /// <param name="schema">The schema to check.</param>
    /// <returns>True when a reference is involved.</returns>
    static bool IsReference(JsonSchema schema) =>
        schema.Reference is not null ||
        schema.AnyOf.Concat(schema.OneOf).Concat(schema.AllOf).Any(_ => _.Reference is not null && _.ActualSchema.Type.HasFlag(JsonObjectType.Array));

    static JsonSchemaProperty? FindProperty(JsonSchema schema, IPropertyPathSegment segment) =>
        schema.GetFlattenedProperties().SingleOrDefault(_ => _.Name.Equals(segment.Value, StringComparison.OrdinalIgnoreCase));

    static JsonSchema Descend(JsonSchemaProperty schemaProperty, out bool enteredReference)
    {
        enteredReference = false;
        if (schemaProperty.IsArray)
        {
            return schemaProperty.Item!.Reference ?? schemaProperty.Item;
        }

        var resolved = schemaProperty.ActualTypeSchema;
        if (IsReference(schemaProperty) && resolved.Type.HasFlag(JsonObjectType.Array) && resolved.Item is not null)
        {
            enteredReference = true;
            return resolved.Item.Reference ?? resolved.Item;
        }

        return resolved;
    }
}
