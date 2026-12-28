// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections;
using System.Dynamic;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts.ReadModels;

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
    /// <param name="timeOfDayFormat">The <see cref="TimeOfDayFormat"/> the read model stores times of day in.</param>
    /// <returns>Whether the state was edited.</returns>
    internal static bool Remove(ExpandoObject state, ChildRemovedFromAll childRemoved, TimeOfDayFormat timeOfDayFormat = TimeOfDayFormat.Date)
    {
        var segments = childRemoved.ChildrenProperty.Segments.Select(_ => _.Value).ToArray();
        return VisitPath(state, segments, 0, childRemoved, timeOfDayFormat);
    }

    static bool VisitPath(IDictionary<string, object?> document, string[] segments, int index, ChildRemovedFromAll childRemoved, TimeOfDayFormat timeOfDayFormat)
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
            return VisitChildCollection(value, childRemoved, timeOfDayFormat);
        }

        if (value is IDictionary<string, object?> nested)
        {
            return VisitPath(nested, segments, index + 1, childRemoved, timeOfDayFormat);
        }

        var removed = false;
        if (value is IEnumerable collection)
        {
            foreach (var item in collection.OfType<IDictionary<string, object?>>())
            {
                removed |= VisitPath(item, segments, index + 1, childRemoved, timeOfDayFormat);
            }
        }

        return removed;
    }

    static bool VisitChildCollection(object value, ChildRemovedFromAll childRemoved, TimeOfDayFormat timeOfDayFormat)
    {
        if (value is IList children && FindChild(children, childRemoved, timeOfDayFormat) is { } child)
        {
            children.Remove(child);
            return true;
        }

        return false;
    }

    static object? FindChild(IList children, ChildRemovedFromAll childRemoved, TimeOfDayFormat timeOfDayFormat)
    {
        var items = children.Cast<object>();
        var child = items.FindByKey(childRemoved.IdentifiedByProperty, childRemoved.Key);
        if (child is not null || timeOfDayFormat != TimeOfDayFormat.Text)
        {
            return child;
        }

        // The store finds a child by the text of its time, whether the key holds the time or that text.
        if (childRemoved.IdentifiedByProperty.IsRoot)
        {
            return items.FirstOrDefault(item => BulkStateValueMatch.TimesKeptAsTextAreEqual(item, childRemoved.Key));
        }

        var segments = childRemoved.IdentifiedByProperty.Segments.ToArray();
        return items.OfType<ExpandoObject>().FirstOrDefault(item => BulkStateValueMatch
            .ExtractLeafValues(item, segments)
            .Any(identity => BulkStateValueMatch.TimesKeptAsTextAreEqual(identity, childRemoved.Key)));
    }
}
