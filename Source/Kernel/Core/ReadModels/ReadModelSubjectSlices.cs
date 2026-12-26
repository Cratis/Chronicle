// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Protects or releases a top-level read model property that holds values of several subjects, one subject at a time.
/// </summary>
/// <param name="rootProperty">The name of the top-level property.</param>
/// <param name="schema">The schema of the top-level property.</param>
/// <param name="subjects">The subject map of the document.</param>
/// <param name="defaultSubject">The subject of the document, if any.</param>
internal sealed class ReadModelSubjectSlices(string rootProperty, JsonSchema schema, IDictionary<string, string> subjects, string? defaultSubject)
{
    readonly string _rootOwner = ReadModelSubjectPath.OwnerOf(rootProperty, subjects, defaultSubject ?? string.Empty);

    /// <summary>
    /// Handles the property.
    /// </summary>
    /// <remarks>
    /// The owner of the whole property handles everything that does not belong to somebody else, so a value no path describes is
    /// still protected. No subject ever sees the value of another one: that would report it as unrecoverable.
    /// </remarks>
    /// <param name="value">The value of the property.</param>
    /// <param name="handleAsOwner">Handles a slice for the owner of the whole property.</param>
    /// <param name="handleAsOther">Handles a slice for another owner; gets that owner, then the owner of the whole property.</param>
    /// <returns>The handled value.</returns>
    public async Task<JsonNode?> Handle(JsonNode? value, Func<string, JsonObject, Task<JsonObject>> handleAsOwner, Func<string, string, JsonObject, Task<JsonObject>> handleAsOther)
    {
        var document = new JsonObject { [rootProperty] = value?.DeepClone() };
        var others = ReadModelSubjectPath.GetProtectedPaths(rootProperty, schema)
            .Select(path => (Names: path.Split(ReadModelSubjectPath.Separator), Owner: ReadModelSubjectPath.OwnerOf(path, subjects, _rootOwner)))
            .Where(_ => _.Owner != _rootOwner && Get(document, _.Names) is not null)
            .GroupBy(_ => _.Owner, _ => _.Names, StringComparer.Ordinal)
            .ToArray();

        // The value of another owner is hidden rather than removed, which keeps the order of the properties.
        var result = (JsonObject)document.DeepClone();
        foreach (var names in others.SelectMany(_ => _))
        {
            Set(result, names, null);
        }

        if (_rootOwner.Length > 0)
        {
            result = await handleAsOwner(_rootOwner, result);
        }

        foreach (var owner in others)
        {
            var slice = new JsonObject();
            foreach (var names in owner)
            {
                Set(slice, names, Get(document, names)!.DeepClone());
            }

            var handled = await handleAsOther(owner.Key, _rootOwner, slice);
            foreach (var names in owner)
            {
                Set(result, names, Get(handled, names)?.DeepClone());
            }
        }

        return result[rootProperty]?.DeepClone();
    }

    static JsonNode? Get(JsonObject document, string[] names)
    {
        JsonNode? current = document;
        foreach (var name in names)
        {
            current = (current as JsonObject)?[name];
        }

        return current;
    }

    static void Set(JsonObject document, string[] names, JsonNode? value)
    {
        var parent = document;
        foreach (var name in names[..^1])
        {
            if (parent[name] is not JsonObject child)
            {
                child = [];
                parent[name] = child;
            }

            parent = child;
        }

        parent[names[^1]] = value;
    }
}
