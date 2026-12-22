// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents what to fill in an object of one schema: the properties that declare a default and the nested objects and
/// array items that hold some, computed once per schema instance.
/// </summary>
/// <param name="entries">The properties to visit.</param>
internal sealed class DefaultFillPlan(IReadOnlyList<DefaultFillPlan.Entry> entries)
{
    /// <summary>
    /// The plan of a schema with nothing to fill.
    /// </summary>
    public static readonly DefaultFillPlan None = new([]);

    /// <summary>
    /// Gets whether there is nothing to fill.
    /// </summary>
    public bool IsEmpty => entries.Count == 0;

    /// <summary>
    /// Builds the plan for an object schema.
    /// </summary>
    /// <param name="schema">The <see cref="JsonSchema"/> of the object.</param>
    /// <param name="typeFormats">The <see cref="ITypeFormats"/> the content is converted with.</param>
    /// <returns>The <see cref="DefaultFillPlan"/>.</returns>
    public static DefaultFillPlan For(JsonSchema schema, ITypeFormats typeFormats) =>
        ReachesDefault(schema, []) ? Build(schema, typeFormats, []) : None;

    /// <summary>
    /// Fills an object of content.
    /// </summary>
    /// <param name="content">The content to fill.</param>
    /// <returns>A filled copy, or null when nothing was absent.</returns>
    public ExpandoObject? Fill(ExpandoObject content)
    {
        IDictionary<string, object?> source = content;
        Dictionary<string, object?>? changes = null;
        foreach (var entry in entries)
        {
            if (!TryFind(source, entry.Name, out var key, out var value))
            {
                if (entry.HasDefault)
                {
                    var defaultValue = entry.CreateValue();
                    (changes ??= [])[entry.Name] = entry.FillNested(defaultValue) ?? defaultValue;
                }

                continue;
            }

            var filled = entry.FillNested(value);
            if (filled is not null)
            {
                (changes ??= [])[key] = filled;
            }
        }

        if (changes is null)
        {
            return null;
        }

        var copy = new ExpandoObject();
        IDictionary<string, object?> target = copy;
        foreach (var (key, value) in source)
        {
            target[key] = value;
        }

        foreach (var (key, value) in changes)
        {
            target[key] = value;
        }

        return copy;
    }

    /// <summary>
    /// Fills an object of JSON content in place.
    /// </summary>
    /// <param name="content">The content to fill.</param>
    /// <returns>True if anything was filled.</returns>
    public bool Fill(JsonObject content)
    {
        var changed = false;
        foreach (var entry in entries)
        {
            if (!TryFind(content, entry.Name, out var value))
            {
                if (entry.HasDefault)
                {
                    var defaultValue = entry.CreateNode();
                    entry.FillNestedJson(defaultValue);
                    content[entry.Name] = defaultValue;
                    changed = true;
                }

                continue;
            }

            changed |= entry.FillNestedJson(value);
        }

        return changed;
    }

    static bool ReachesDefault(JsonSchema schema, HashSet<(Uri Resource, JsonObject Root, string Origin)> visited)
    {
        // Looks at each declaration once, so types that refer to each other cost their number and not their combinations.
        if (!visited.Add(schema.DeclarationIdentity))
        {
            return false;
        }

        foreach (var property in schema.Properties.Values)
        {
            if (IsProtected(property))
            {
                continue;
            }

            if (property.TryGetDeclaredDefault(out _))
            {
                return true;
            }

            var (nested, items) = NestedSchemas(property);
            if ((nested ?? items) is { } child && ReachesDefault(child, visited))
            {
                return true;
            }
        }

        return false;
    }

    static DefaultFillPlan Build(JsonSchema schema, ITypeFormats typeFormats, HashSet<(Uri Resource, JsonObject Root, string Origin)> visiting)
    {
        // A recursive schema is filled down to the first repetition; below that the content is left as stored. Resolving a
        // reference gives a new instance every time, so only the declaration identifies a schema that reaches itself.
        var identity = schema.DeclarationIdentity;
        if (!visiting.Add(identity))
        {
            return None;
        }

        var entries = new List<Entry>();
        foreach (var (name, property) in schema.Properties)
        {
            // A protected value is never filled or looked into: its stored form is not the plaintext the schema describes.
            if (IsProtected(property))
            {
                continue;
            }

            var hasDefault = property.TryGetDeclaredDefault(out _) && !property.HasSchemaMetadata();
            var (nestedSchema, itemSchema) = NestedSchemas(property);
            var nested = nestedSchema is null ? None : Build(nestedSchema, typeFormats, visiting);
            var items = itemSchema is null ? None : Build(itemSchema, typeFormats, visiting);
            if (hasDefault || !nested.IsEmpty || !items.IsEmpty)
            {
                entries.Add(new(name, property, hasDefault, typeFormats, nested, items));
            }
        }

        visiting.Remove(identity);
        return entries.Count == 0 ? None : new(entries);
    }

    static bool IsProtected(JsonSchemaProperty property) =>
        property.GetComplianceMetadata().Any() || property.GetSecurityMetadata().Any();

    static (JsonSchema? Nested, JsonSchema? Items) NestedSchemas(JsonSchemaProperty property)
    {
        var value = ConverterSchemas.ResolveNullable(property);
        var type = ConverterSchemas.TypeOf(value);
        if (type.HasFlag(JsonObjectType.Array) && (value.Item ?? value.ActualSchema.Item) is { } item)
        {
            var itemValue = ConverterSchemas.ResolveNullable(item);
            var isObject = ConverterSchemas.TypeOf(itemValue).HasFlag(JsonObjectType.Object) && !itemValue.IsDictionary;
            return (null, isObject ? itemValue.ActualTypeSchema : null);
        }

        return type.HasFlag(JsonObjectType.Object) && !value.IsDictionary
            ? (value.ActualTypeSchema, null)
            : (null, null);
    }

    static bool TryFind(IDictionary<string, object?> source, string name, out string key, out object? value)
    {
        if (source.TryGetValue(name, out value))
        {
            key = name;
            return true;
        }

        foreach (var candidate in source)
        {
            if (candidate.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                (key, value) = (candidate.Key, candidate.Value);
                return true;
            }
        }

        key = name;
        return false;
    }

    static bool TryFind(JsonObject source, string name, out JsonNode? value)
    {
        if (source.TryGetPropertyValue(name, out value))
        {
            return true;
        }

        foreach (var candidate in source)
        {
            if (candidate.Key.Equals(name, StringComparison.OrdinalIgnoreCase))
            {
                value = candidate.Value;
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Represents one property of a <see cref="DefaultFillPlan"/>.
    /// </summary>
    /// <param name="Name">The name of the property.</param>
    /// <param name="Property">The <see cref="JsonSchemaProperty"/>.</param>
    /// <param name="HasDefault">Whether an absent value is filled from the declared default.</param>
    /// <param name="TypeFormats">The <see cref="ITypeFormats"/> the default is converted with.</param>
    /// <param name="Nested">The plan for the object the property holds.</param>
    /// <param name="Items">The plan for the objects the property's array holds.</param>
    internal sealed record Entry(string Name, JsonSchemaProperty Property, bool HasDefault, ITypeFormats TypeFormats, DefaultFillPlan Nested, DefaultFillPlan Items)
    {
        /* A scalar default is immutable and shared; a structured one is created per fill so no reader can change another's. */
        readonly bool _isStructured = Property.TryGetDeclaredDefault(out var declared) && declared is JsonObject or JsonArray;
        readonly object? _scalar = HasDefault && !(Property.TryGetDeclaredDefault(out var declared) && declared is JsonObject or JsonArray) ? Property.GetDefaultValue(TypeFormats) : null;

        /// <summary>
        /// Creates the default value as event content holds it.
        /// </summary>
        /// <returns>The value.</returns>
        public object? CreateValue() => _isStructured ? Property.GetDefaultValue(TypeFormats) : _scalar;

        /// <summary>
        /// Creates the default value as JSON.
        /// </summary>
        /// <returns>The value.</returns>
        public JsonNode? CreateNode() => Property.TryGetDeclaredDefault(out var declared) ? declared?.DeepClone() : null;

        /// <summary>
        /// Fills the object or array items a present value holds.
        /// </summary>
        /// <param name="value">The present value.</param>
        /// <returns>The filled value, or null when nothing was absent.</returns>
        public object? FillNested(object? value)
        {
            if (value is ExpandoObject child)
            {
                return Nested.IsEmpty ? null : Nested.Fill(child);
            }

            if (Items.IsEmpty || value is string || value is not IEnumerable enumerable)
            {
                return null;
            }

            var items = enumerable.Cast<object?>().ToArray();
            var changed = false;
            for (var index = 0; index < items.Length; index++)
            {
                if (items[index] is ExpandoObject item && Items.Fill(item) is { } filled)
                {
                    items[index] = filled;
                    changed = true;
                }
            }

            return changed ? items : null;
        }

        /// <summary>
        /// Fills, in place, the object or array items a present JSON value holds.
        /// </summary>
        /// <param name="value">The present value.</param>
        /// <returns>True if anything was filled.</returns>
        public bool FillNestedJson(JsonNode? value)
        {
            if (value is JsonObject child)
            {
                return !Nested.IsEmpty && Nested.Fill(child);
            }

            if (Items.IsEmpty || value is not JsonArray array)
            {
                return false;
            }

            var changed = false;
            foreach (var item in array.OfType<JsonObject>())
            {
                changed |= Items.Fill(item);
            }

            return changed;
        }
    }
}
