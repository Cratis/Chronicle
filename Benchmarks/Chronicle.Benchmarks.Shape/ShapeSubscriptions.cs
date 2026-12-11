// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Selects observer and constraint inputs from related event type groups.
/// </summary>
/// <param name="profile">The workload profile.</param>
/// <param name="groups">The available event source groups in rank order.</param>
internal sealed class ShapeSubscriptions(ShapeProfile profile, ImmutableArray<ShapeEventSourceType> groups)
{
    readonly ZipfTable _groupWeights = new(groups.Length);

    /// <summary>
    /// Generates projections with root inputs and the configured shares of children and joins.
    /// </summary>
    /// <returns>The ordered projection definitions.</returns>
    internal ImmutableArray<ShapeProjection> Projections()
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "projection");
        var settings = profile.Observers;
        var children = Intervals(random, settings.ProjectionChildEvery);
        var joins = Intervals(random, settings.ProjectionJoinEvery);
        return [.. Enumerable.Range(0, profile.Projections).Select(index =>
        {
            var group = _groupWeights.Sample(random);
            var roots = AcrossGroups(random, group, settings.ProjectionEventTypes, groups.Length);
            var childTypes = children[index] ? FromAnotherGroup(random, group, 2) : [];
            var joinTypes = joins[index] ? FromAnotherGroup(random, group, 1) : [];
            return new ShapeProjection(Name("projection", index), Name("read-model", index), roots, childTypes, joinTypes);
        })];
    }

    /// <summary>
    /// Generates reducers with event types drawn from one source group each.
    /// </summary>
    /// <returns>The ordered reducer definitions.</returns>
    internal ImmutableArray<ShapeReducer> Reducers()
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "reducer");
        var count = profile.Observers.ReducerEventTypes;
        return [.. Enumerable.Range(0, profile.Reducers).Select(index =>
        {
            var group = FindGroup(_groupWeights.Sample(random), count);
            return new ShapeReducer(Name("reducer", index), Name("read-model", profile.Projections + index), FromGroup(random, group, count));
        })];
    }

    /// <summary>
    /// Generates reactors with event types drawn from one or two source groups each.
    /// </summary>
    /// <returns>The ordered reactor definitions.</returns>
    internal ImmutableArray<ShapeReactor> Reactors()
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "reactor");
        var count = profile.Observers.ReactorEventTypes;
        return [.. Enumerable.Range(0, profile.Reactors).Select(index =>
        {
            var group = _groupWeights.Sample(random);
            var next = NextGroup(group);
            if (groups[group].EventTypeIds.Length + (next == group ? 0 : groups[next].EventTypeIds.Length) < count)
            {
                group = FindGroup(group, count);
            }

            return new ShapeReactor(Name("reactor", index), AcrossGroups(random, group, count, Math.Min(groups.Length, 2)));
        })];
    }

    /// <summary>
    /// Generates unique property and unique event type constraints in the configured shares.
    /// </summary>
    /// <returns>The ordered constraint definitions.</returns>
    internal ImmutableArray<ShapeConstraint> Constraints()
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "constraint");
        var uniqueTypes = ShapeCatalogDefinitions.SelectFlags(
            random, profile.Constraints, ShapeCatalogDefinitions.RoundedShare(profile.Constraints, profile.ConstraintUniqueEventTypePerMille, 1000));
        return [.. Enumerable.Range(0, profile.Constraints).Select(index =>
        {
            var group = _groupWeights.Sample(random);
            var eventTypeUnique = uniqueTypes[index];
            var count = eventTypeUnique ? 1 : Math.Min(groups[group].EventTypeIds.Length, 1 + random.Next(2));
            return new ShapeConstraint(
                Name("constraint", index),
                eventTypeUnique ? ShapeConstraintKind.UniqueEventType : ShapeConstraintKind.UniqueProperty,
                FromGroup(random, group, count),
                eventTypeUnique ? null : "p0");
        })];
    }

    static string Name(string kind, int index) => ShapeIdentifiers.Name(kind, index);

    bool[] Intervals(ShapeRandom random, int every) => ShapeCatalogDefinitions.SelectFlags(
        random, profile.Projections, ShapeCatalogDefinitions.RoundedShare(profile.Projections, 1, every));

    int NextGroup(int group) => (group + 1) % groups.Length;

    int FindGroup(int start, int count, int excluded = -1)
    {
        var group = start;
        do
        {
            if (group != excluded && groups[group].EventTypeIds.Length >= count)
            {
                return group;
            }

            group = NextGroup(group);
        }
        while (group != start);

        throw new InvalidShapeProfile("No eligible source group has enough event types for the requested fan-in.");
    }

    ImmutableArray<string> FromAnotherGroup(ShapeRandom random, int root, int count) =>
        FromGroup(random, FindGroup(NextGroup(root), count, root), count);

    ImmutableArray<string> AcrossGroups(ShapeRandom random, int group, int count, int maxGroups)
    {
        var selected = ImmutableArray.CreateBuilder<string>();
        for (var visited = 0; visited < maxGroups && selected.Count < count; visited++, group = NextGroup(group))
        {
            var available = Math.Min(groups[group].EventTypeIds.Length, count - selected.Count);
            selected.AddRange(FromGroup(random, group, available));
        }

        return selected.Count == count
            ? selected.ToImmutable()
            : throw new InvalidShapeProfile("There are not enough event types for the requested fan-in.");
    }

    ImmutableArray<string> FromGroup(ShapeRandom random, int group, int count)
    {
        var ids = groups[group].EventTypeIds.ToArray();
        random.Shuffle(ids);
        return [.. ids.AsSpan(0, count)];
    }
}
