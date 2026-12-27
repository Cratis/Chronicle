// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections.Definitions;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections;

/// <summary>
/// Finds the properties of a read model that the joins of a projection look documents up by.
/// </summary>
/// <remarks>
/// A join on the root, or on an object nested in it, looks up by the property it joins on. A join in a collection of children
/// looks up by what identifies the child, and one in an object nested in a child by the property it joins on.
/// </remarks>
internal static class JoinedProperties
{
    static readonly PropertyPath _key = new("id");

    /// <summary>
    /// Determines whether a projection has any joins.
    /// </summary>
    /// <param name="definition">The projection.</param>
    /// <returns>Whether there are joins at any level.</returns>
    internal static bool HasJoins(ProjectionDefinition definition) => Of(definition).Any();

    /// <summary>
    /// Finds the properties joins look up by that no declared index of the read model starts with.
    /// </summary>
    /// <param name="definition">The projection.</param>
    /// <param name="readModel">The read model it fills.</param>
    /// <returns>The full paths, without markers for collections.</returns>
    internal static IEnumerable<string> WithoutIndex(ProjectionDefinition definition, ReadModelDefinition readModel)
    {
        // Only the leading property of an index helps a lookup by that property alone. The key of the document always has one.
        var indexed = readModel.Indexes.Select(index => PathOf(index.Properties[0].Path)).ToHashSet(StringComparer.Ordinal);
        return Of(definition).Select(PathOf).Distinct().Where(path => !path.Equals(_key.Path, StringComparison.OrdinalIgnoreCase) && !indexed.Contains(path));
    }

    static IEnumerable<PropertyPath> Of(ProjectionDefinition definition) =>
        definition.Join.Values.Select(join => join.On)
            .Concat(OfNested(definition, PropertyPath.Root))
            .Concat(OfChildren(definition, PropertyPath.Root));

    static IEnumerable<PropertyPath> OfNested(ProjectionDefinition definition, PropertyPath parent) =>
        (definition.Nested ?? new Dictionary<PropertyPath, ChildrenDefinition>()).SelectMany(nested =>
            nested.Value.Join.Values.Select(join => parent + nested.Key + join.On).Concat(OfNested(nested.Value, parent + nested.Key)));

    static IEnumerable<PropertyPath> OfChildren(ProjectionDefinition definition, PropertyPath parent) =>
        definition.Children.SelectMany(child =>
        {
            var path = parent + child.Key;
            var isJoined = child.Value.Join.Count > 0 || child.Value.RemovedWithJoin.Count > 0;
            PropertyPath[] own = isJoined ? [path + (child.Value.IdentifiedBy.IsRoot ? _key : child.Value.IdentifiedBy)] : [];
            return own.Concat(OfNested(child.Value, path)).Concat(OfChildren(child.Value, path));
        });

    static string PathOf(PropertyPath path) => string.Join('.', path.Segments.Select(segment => segment.Value));
}
