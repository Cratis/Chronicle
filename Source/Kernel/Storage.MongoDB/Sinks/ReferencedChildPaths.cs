// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Answers whether a schema path goes through a child collection that is a reference to an array definition.
/// </summary>
/// <remarks>
/// Resolving the path is left to the shared <see cref="JsonSchemaExtensions.GetSchemaForPropertyPath"/> and
/// <see cref="JsonSchemaExtensions.GetSchemaPropertyForPropertyPath"/>; they do not report whether a reference was met,
/// and the sink needs that to limit legacy stored-shape matching to referenced collections.
/// </remarks>
internal static class ReferencedChildPaths
{
    /// <summary>
    /// Gets whether a path goes through a collection that is a reference.
    /// </summary>
    /// <param name="root">The schema the path starts at.</param>
    /// <param name="propertyPath">The path to check.</param>
    /// <param name="includingLast">Whether the last segment counts; false when the path ends at a property rather than entering it.</param>
    /// <returns>True when a collection along the path is a reference.</returns>
    internal static bool GoesThroughReference(JsonSchema root, PropertyPath propertyPath, bool includingLast)
    {
        var segments = propertyPath.Segments.ToArray();
        var prefix = new PropertyPath(string.Empty);
        var count = includingLast ? segments.Length : segments.Length - 1;
        for (var index = 0; index < count; index++)
        {
            prefix += segments[index];
            if (root.GetSchemaPropertyForPropertyPath(prefix)?.IsReferencedCollection() == true)
            {
                return true;
            }
        }

        return false;
    }
}
