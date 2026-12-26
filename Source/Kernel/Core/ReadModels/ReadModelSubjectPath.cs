// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using System.Runtime.CompilerServices;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Works with the keys of a read model's compliance subject map that address a nested property: its property names joined with
/// a <see cref="Separator"/>.
/// </summary>
/// <remarks>
/// A path stops at the first array: a collection belongs to one subject as a whole.
/// </remarks>
internal static class ReadModelSubjectPath
{
    /// <summary>
    /// The separator between the property names of a path.
    /// </summary>
    public const char Separator = '/';

    static readonly ConditionalWeakTable<JsonSchema, ConcurrentDictionary<string, IReadOnlyList<string>>> _protectedPaths = new();

    /// <summary>
    /// Gets whether a key addresses a nested property.
    /// </summary>
    /// <param name="key">The key to check.</param>
    /// <returns>True when the key is a path; false when it names a top-level property.</returns>
    public static bool IsNested(string key) => key.Contains(Separator);

    /// <summary>
    /// Gets the key for a property.
    /// </summary>
    /// <param name="propertyPath">The path of the property.</param>
    /// <returns>The key, up to and including the first array.</returns>
    public static string From(PropertyPath propertyPath)
    {
        var names = new List<string>();
        foreach (var segment in propertyPath.Segments)
        {
            if (segment is not PropertyName and not ArrayProperty)
            {
                break;
            }

            names.Add(segment.Value);
            if (segment is ArrayProperty)
            {
                break;
            }
        }

        return string.Join(Separator, names);
    }

    /// <summary>
    /// Gets the key under which the owner of a written property is looked up.
    /// </summary>
    /// <remarks>
    /// A write can reach inside a value that is protected as a whole, such as a recursive type. That value has one owner, so the key is
    /// the path of the value.
    /// </remarks>
    /// <param name="propertyPath">The path of the property.</param>
    /// <param name="schema">The schema of the read model.</param>
    /// <returns>The key, no deeper than the protected value the property is inside.</returns>
    public static string From(PropertyPath propertyPath, JsonSchema schema)
    {
        var key = From(propertyPath);
        if (!IsNested(key))
        {
            return key;
        }

        var rootProperty = propertyPath.Segments.First().Value;
        return schema.GetFlattenedPropertiesByExactName().TryGetValue(rootProperty, out var rootSchema)
            ? GetProtectedPaths(rootProperty, rootSchema).FirstOrDefault(path => Contains(path, key)) ?? key
            : key;
    }

    /// <summary>
    /// Gets whether a key addresses a property or anything inside it.
    /// </summary>
    /// <param name="path">The key of the property.</param>
    /// <param name="candidate">The key to check.</param>
    /// <returns>True when the candidate is the property or is inside it.</returns>
    public static bool Contains(string path, string candidate) =>
        candidate == path || IsInside(path, candidate);

    /// <summary>
    /// Gets whether a key addresses something inside a property.
    /// </summary>
    /// <param name="path">The key of the property.</param>
    /// <param name="candidate">The key to check.</param>
    /// <returns>True when the candidate is inside the property.</returns>
    public static bool IsInside(string path, string candidate) =>
        candidate.Length > path.Length && candidate[path.Length] == Separator && candidate.StartsWith(path, StringComparison.Ordinal);

    /// <summary>
    /// Gets the subject that owns the value at a path: the one with the longest matching key.
    /// </summary>
    /// <param name="path">The path of the value.</param>
    /// <param name="subjects">The subject map.</param>
    /// <param name="defaultSubject">The subject of the document.</param>
    /// <returns>The owning subject.</returns>
    public static string OwnerOf(string path, IDictionary<string, string> subjects, string defaultSubject)
    {
        while (true)
        {
            if (subjects.TryGetValue(path, out var subject))
            {
                return subject;
            }

            var separator = path.LastIndexOf(Separator);
            if (separator < 0)
            {
                return defaultSubject;
            }

            path = path[..separator];
        }
    }

    /// <summary>
    /// Gets the paths of the protected values in a top-level property.
    /// </summary>
    /// <param name="rootProperty">The name of the top-level property.</param>
    /// <param name="schema">The schema of the top-level property.</param>
    /// <returns>The paths; only the name of the property itself when it is protected as a whole.</returns>
    public static IReadOnlyList<string> GetProtectedPaths(string rootProperty, JsonSchema schema) =>
        _protectedPaths.GetOrCreateValue(schema).GetOrAdd(rootProperty, FindProtectedPaths, schema);

    static IReadOnlyList<string> FindProtectedPaths(string rootProperty, JsonSchema schema)
    {
        var paths = new List<string>();

        // A path with this name would be ambiguous.
        if (IsNested(rootProperty))
        {
            paths.Add(rootProperty);
        }
        else
        {
            Collect(schema, rootProperty, [], paths);
        }

        return paths;
    }

    static void Collect(JsonSchema schema, string path, HashSet<string> ancestors, List<string> paths)
    {
        if (!schema.HasSchemaMetadata())
        {
            return;
        }

        // Resolving a reference yields a new instance, so a recursive schema is recognized by its structural key.
        var actual = schema.ActualTypeSchema;
        var key = actual.GetStructuralKey();
        if (IsProtectedAsAWhole(schema, actual) || !ancestors.Add(key))
        {
            paths.Add(path);
            return;
        }

        var found = paths.Count;
        foreach (var property in actual.GetFlattenedProperties().DistinctBy(_ => _.Name))
        {
            Collect(property, $"{path}{Separator}{property.Name}", ancestors, paths);
        }

        ancestors.Remove(key);

        // The metadata is there, but no property carries it. The value then has one owner as a whole.
        if (paths.Count == found)
        {
            paths.Add(path);
        }
    }

    static bool IsProtectedAsAWhole(JsonSchema schema, JsonSchema actual) =>
        IsClassified(schema) ||
        IsClassified(actual) ||
        actual.IsArray ||
        schema.DescribesGeospatialValue() ||
        actual.AdditionalPropertiesSchema?.HasSchemaMetadata() == true ||
        actual.GetFlattenedProperties().Any(_ => IsNested(_.Name));

    static bool IsClassified(JsonSchema schema) =>
        schema.GetSchemaMetadata(SchemaMetadataCategory.Compliance).Any() ||
        schema.GetSchemaMetadata(SchemaMetadataCategory.Security).Any();
}
