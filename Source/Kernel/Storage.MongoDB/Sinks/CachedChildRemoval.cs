// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using Cratis.Chronicle.Changes;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Removes a child from cached parent state without discarding pending bulk changes.
/// </summary>
internal static class CachedChildRemoval
{
    /// <summary>
    /// Removes the identified child from every matching collection in a cached document.
    /// </summary>
    /// <param name="state">The cached parent state to update in place.</param>
    /// <param name="childRemoved">The child and collection path to remove from.</param>
    /// <returns>Whether the state was edited.</returns>
    internal static bool Remove(ExpandoObject state, ChildRemovedFromAll childRemoved)
    {
        var segments = childRemoved.ChildrenProperty.Segments.Select(_ => _.Value).ToArray();
        return VisitPath(state, segments, 0, childRemoved);
    }

    static bool VisitPath(IDictionary<string, object?> document, string[] segments, int index, ChildRemovedFromAll childRemoved)
    {
        if (index >= segments.Length)
        {
            return false;
        }

        if (!document.TryGetValue(segments[index], out var value) || value is null)
        {
            return false;
        }

        if (index == segments.Length - 1)
        {
            return VisitChildCollection(value, childRemoved);
        }

        if (value is IDictionary<string, object?> nested)
        {
            return VisitPath(nested, segments, index + 1, childRemoved);
        }

        var removed = false;
        if (value is IEnumerable collection)
        {
            foreach (var item in collection.OfType<IDictionary<string, object?>>())
            {
                removed |= VisitPath(item, segments, index + 1, childRemoved);
            }
        }

        return removed;
    }

    static bool VisitChildCollection(object value, ChildRemovedFromAll childRemoved)
    {
        if (value is IList children && children.Cast<object>().FindByKey(childRemoved.IdentifiedByProperty, childRemoved.Key) is { } child)
        {
            children.Remove(child);
            return true;
        }

        return false;
    }
}
