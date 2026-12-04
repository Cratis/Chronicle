// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using Cratis.Chronicle.Dynamic;
using Cratis.Chronicle.Objects;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Recovers the array indexers of a nested parent from its root document.
/// </summary>
internal static class SinkParentIndexers
{
    /// <summary>
    /// Finds the unique, addressable path to the matched parent without modifying the document.
    /// </summary>
    /// <param name="root">The root document returned by the sink.</param>
    /// <param name="parent">The matched parent's projection.</param>
    /// <param name="leafPath">The collection path of the event's target child.</param>
    /// <param name="parentKey">The parent identifier supplied by the event.</param>
    /// <returns>Root-to-parent indexers, or null when the complete path cannot be determined.</returns>
    internal static ArrayIndexer[]? Recover(ExpandoObject? root, IProjection parent, PropertyPath leafPath, object parentKey)
    {
        var levels = GetLevels(parent, leafPath);
        if (root is null || levels.Length == 0)
        {
            return null;
        }

        var matches = FindMatches(root, levels, parentKey).Take(2).ToArray();
        return matches is [var match] ? match : null;
    }

    static CollectionLevel[] GetLevels(IProjection parent, PropertyPath leafPath)
    {
        var projections = new Stack<IProjection>();
        for (IProjection? current = parent; current is { HasParent: true }; current = current.Parent)
        {
            projections.Push(current);
        }

        var segments = leafPath.Segments.ToArray();
        var levels = new List<CollectionLevel>();
        var offset = 0;
        foreach (var projection in projections)
        {
            var end = Array.FindIndex(segments, offset, segment => segment is ArrayProperty) + 1;
            if (end == 0 ||
                PropertyPath.CreateFrom(segments[..end]) != projection.ChildrenPropertyPath ||
                !projection.IdentifiedByProperty.IsSet)
            {
                return [];
            }

            levels.Add(new(projection.ChildrenPropertyPath, PropertyPath.CreateFrom(segments[offset..end]), projection.IdentifiedByProperty));
            offset = end;
        }

        // The only array not covered by the parent indexers must be the leaf itself.
        return offset < segments.Length && Array.FindIndex(segments, offset, segment => segment is ArrayProperty) == segments.Length - 1
            ? levels.ToArray()
            : [];
    }

    static IEnumerable<ArrayIndexer[]?> FindMatches(ExpandoObject target, CollectionLevel[] levels, object parentKey)
    {
        var level = levels[0];
        if (!ChildIdentity.TryGetValue(target, level.RelativePath, out var value) || value is not IEnumerable collection)
        {
            yield break;
        }

        var children = collection.OfType<ExpandoObject>().ToArray();
        if (levels.Length == 1)
        {
            foreach (var child in children)
            {
                var identifier = IdentifierOf(child, level);
                if (identifier is not null && KeyValueEquality.AreEqual(identifier, parentKey))
                {
                    yield return IsUnique(children, level, identifier)
                        ? [new ArrayIndexer(level.Path, level.IdentifiedBy, identifier)]
                        : null;
                }
            }
            yield break;
        }

        var descendants = levels[1..];
        foreach (var child in children)
        {
            foreach (var match in FindMatches(child, descendants, parentKey))
            {
                // Keep unaddressable matches in the result set so they cannot hide ambiguity.
                var identifier = IdentifierOf(child, level);
                yield return match is not null && identifier is not null && IsUnique(children, level, identifier)
                    ? [new ArrayIndexer(level.Path, level.IdentifiedBy, identifier), .. match]
                    : null;
            }
        }
    }

    static object? IdentifierOf(ExpandoObject child, CollectionLevel level) =>
        ChildIdentity.TryGetValue(child, level.IdentifiedBy, out var identifier) ? identifier : null;

    static bool IsUnique(ExpandoObject[] siblings, CollectionLevel level, object identifier) =>
        siblings.Count(sibling => IdentifierOf(sibling, level)?.IsEqualTo(identifier) == true) == 1;

    sealed record CollectionLevel(PropertyPath Path, PropertyPath RelativePath, PropertyPath IdentifiedBy);
}
