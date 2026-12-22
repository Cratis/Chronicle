// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.ReadModels;

public sealed partial class DecisionReads
{
    static bool HasHierarchy(ProjectionDefinition definition) =>
        definition.Children is { Count: > 0 } || definition.Nested is { Count: > 0 };

    static IEnumerable<ChildrenDefinition> HierarchyNodes(IDictionary<string, ChildrenDefinition>? levels)
    {
        foreach (var level in levels?.Values.AsEnumerable() ?? [])
        {
            yield return level;
            foreach (var descendant in HierarchyNodes(level.Nested).Concat(HierarchyNodes(level.Children)))
            {
                yield return descendant;
            }
        }
    }

    static IEnumerable<EventType> ContributingTypes(ProjectionDefinition definition) =>
        (definition.From?.Keys.AsEnumerable() ?? []).Concat(definition.RemovedWith?.Keys.AsEnumerable() ?? [])
            .Concat(HierarchyNodes(definition.Children).Concat(HierarchyNodes(definition.Nested)).SelectMany(level =>
                (level.From?.Keys.AsEnumerable() ?? []).Concat(level.RemovedWith?.Keys.AsEnumerable() ?? [])));

    static (DecisionReadRefusalReason? Reason, EventType[] Types) AssessHierarchy(ProjectionDefinition root, bool streamScoped)
    {
        var children = HierarchyNodes(root.Children).ToArray();
        var nested = HierarchyNodes(root.Nested).ToArray();
        var levels = children.Concat(nested).ToArray();
        if (levels.Any(level => level.Join is { Count: > 0 } || level.RemovedWithJoin is { Count: > 0 }))
        {
            return (DecisionReadRefusalReason.Join, []);
        }
        if (levels.Any(level => level.FromEventProperty is not null))
        {
            return (DecisionReadRefusalReason.FromEventProperty, []);
        }
        if (streamScoped || root.Graph is not null || levels.Any(HasUnsupportedHierarchyLevel) ||
            (children.Length > 0 && HasOwnRootMappings(root)))
        {
            return (DecisionReadRefusalReason.Hierarchy, []);
        }
        if (!HasSourceRouting(root, levels, nested) || children.SelectMany(HierarchyRoutes).Any(route => IsLegacySourceSpelling(route.Key)))
        {
            return (DecisionReadRefusalReason.NotEventSourceKeyed, []);
        }
        if (children.SelectMany(HierarchyRoutes).Any(route => !IsSource(route.Key) && !IsPlainPropertyPath(route.Key!)) ||
            HasConflictingChildRoutes(root.Children))
        {
            return (DecisionReadRefusalReason.Hierarchy, []);
        }
        return (null, ContributingTypes(root).DistinctBy(type => type.Id).ToArray());
    }

    static bool HasUnsupportedHierarchyLevel(ChildrenDefinition level) =>
        level.Children is { Count: > 0 } || level.All?.Properties is { Count: > 0 };

    /// <summary>
    /// Checks whether the root maps event types or properties of its own.
    /// </summary>
    /// <param name="root">The root definition.</param>
    /// <returns>True when the root has mappings of its own.</returns>
    /// <remarks>
    /// With event types of its own, the kernel can fall back to history or a sink lookup in another root.
    /// With none, the parent resolver returns the parent key directly, regardless of the child key.
    /// </remarks>
    static bool HasOwnRootMappings(ProjectionDefinition root) =>
        root.From is { Count: > 0 } || root.RemovedWith is { Count: > 0 } || root.Nested is { Count: > 0 } ||
        root.All?.Properties is { Count: > 0 };

    static bool HasSourceRouting(ProjectionDefinition root, ChildrenDefinition[] levels, ChildrenDefinition[] nested) =>
        RootRoutesBySource(root) &&
        levels.SelectMany(HierarchyRoutes).All(route => IsSource(route.ParentKey)) &&
        nested.SelectMany(HierarchyRoutes).All(route => IsSource(route.Key));

    static bool RootRoutesBySource(ProjectionDefinition root) =>
        (root.From?.Values.All(from => IsSource(from.Key) && IsSource(from.ParentKey)) ?? true) &&
        (root.RemovedWith?.Values.All(removed => IsSource(removed.Key) && IsSource(removed.ParentKey)) ?? true) &&
        IsSource(root.All?.Key);

    static bool HasConflictingChildRoutes(IDictionary<string, ChildrenDefinition>? children)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var child in children?.Values.AsEnumerable() ?? [])
        {
            foreach (var group in HierarchyRoutes(child).Concat(HierarchyNodes(child.Nested).SelectMany(HierarchyRoutes)).GroupBy(route => route.Type.Id))
            {
                if (!seen.Add(group.Key) || group.Select(route => NormalizeKey(route.Key)).Distinct(StringComparer.Ordinal).Skip(1).Any())
                {
                    return true;
                }
            }
        }
        return false;
    }

    static IEnumerable<(EventType Type, string? Key, string? ParentKey)> HierarchyRoutes(ChildrenDefinition level) =>
        (level.From?.AsEnumerable() ?? []).Select(pair => (pair.Key, (string?)pair.Value.Key, pair.Value.ParentKey))
            .Concat((level.RemovedWith?.AsEnumerable() ?? []).Select(pair => (pair.Key, (string?)pair.Value.Key, pair.Value.ParentKey)));

    static bool IsSource(string? expression) => string.IsNullOrEmpty(expression) || expression == "$eventSourceId";

    static bool IsLegacySourceSpelling(string? expression) => string.Equals(expression, "EventSourceId", StringComparison.OrdinalIgnoreCase);

    static bool IsPlainPropertyPath(string expression) =>
        expression is not ("true" or "false" or "True" or "False") &&
        expression.Split('.').All(segment => segment.Length > 0 &&
            (char.IsLetter(segment[0]) || segment[0] == '_') && segment.All(character => char.IsLetterOrDigit(character) || character == '_')) &&
        new PropertyPath(expression).Segments.All(segment => segment is PropertyName);
}
