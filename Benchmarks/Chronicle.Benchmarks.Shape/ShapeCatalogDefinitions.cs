// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;
using System.Text;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Generates source groups and the event and read model definitions used by observers.
/// </summary>
internal static class ShapeCatalogDefinitions
{
    /// <summary>
    /// Generates event types, first giving every source group an initial event type.
    /// </summary>
    /// <param name="profile">The workload profile.</param>
    /// <returns>The ordered event types.</returns>
    internal static ImmutableArray<ShapeEventType> EventTypes(ShapeProfile profile)
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "event-type");
        var groups = new ZipfTable(profile.EventSourceTypes);
        return [.. Enumerable.Range(0, profile.EventTypes).Select(index =>
        {
            var group = index < profile.EventSourceTypes ? index : groups.Sample(random);
            var count = PropertyCount(random, profile.EventTypeProperties);
            var id = ShapeIdentifiers.Name("event-type", index);
            return new ShapeEventType(id, 1, group, count, Schema(id, count));
        })];
    }

    /// <summary>
    /// Generates groups and assigns exact shares of their source, stream, and subject flags.
    /// </summary>
    /// <param name="profile">The workload profile.</param>
    /// <param name="eventTypes">The event types previously assigned to groups.</param>
    /// <returns>The ordered source groups.</returns>
    internal static ImmutableArray<ShapeEventSourceType> EventSourceTypes(ShapeProfile profile, ImmutableArray<ShapeEventType> eventTypes)
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "event-source-type");
        var count = profile.EventSourceTypes;
        var explicitGroups = SelectFlags(random, count, RoundedShare(count, profile.ExplicitEventSourceTypePerMille, 1000));
        var streamGroups = SelectFlags(random, count, RoundedShare(count, profile.StreamGroupsPerMille, 1000));
        var subjectGroups = SelectFlags(random, count, RoundedShare(count, profile.SubjectGroupsPerMille, 1000));
        var typesByGroup = eventTypes.ToLookup(type => type.EventSourceTypeIndex, type => type.Id);
        return [.. Enumerable.Range(0, count).Select(index => new ShapeEventSourceType(
            index,
            ShapeIdentifiers.Name("event-source-type", index),
            explicitGroups[index],
            streamGroups[index] ? string.Create(CultureInfo.InvariantCulture, $"stream-type-{index % profile.StreamTypes}") : null,
            subjectGroups[index],
            [.. typesByGroup[index]]))];
    }

    /// <summary>
    /// Generates read models with property counts drawn from the profile range.
    /// </summary>
    /// <param name="profile">The workload profile.</param>
    /// <returns>The ordered read models.</returns>
    internal static ImmutableArray<ShapeReadModel> ReadModels(ShapeProfile profile)
    {
        var random = ShapeRandom.For(profile.CatalogSeed, "read-model");
        return [.. Enumerable.Range(0, profile.ReadModels).Select(index => new ShapeReadModel(
            ShapeIdentifiers.Name("read-model", index), PropertyCount(random, profile.ReadModelProperties)))];
    }

    /// <summary>
    /// Selects a fixed number of distinct positions by shuffling indices.
    /// </summary>
    /// <param name="random">The scoped random stream.</param>
    /// <param name="count">The number of flags.</param>
    /// <param name="selected">The number of flags to set.</param>
    /// <returns>The selected flags in index order.</returns>
    internal static bool[] SelectFlags(ShapeRandom random, int count, int selected)
    {
        var indices = Enumerable.Range(0, count).ToArray();
        random.Shuffle(indices);
        var flags = new bool[count];
        foreach (var index in indices.AsSpan(0, selected))
        {
            flags[index] = true;
        }

        return flags;
    }

    /// <summary>
    /// Rounds a fractional share to the nearest whole count, with ties rounded up.
    /// </summary>
    /// <param name="count">The number of items.</param>
    /// <param name="numerator">The numerator of the share.</param>
    /// <param name="denominator">The denominator of the share.</param>
    /// <returns>The rounded count.</returns>
    internal static int RoundedShare(int count, int numerator, int denominator) =>
        (int)((((long)count * numerator) + (denominator / 2)) / denominator);

    static int PropertyCount(ShapeRandom random, ShapePropertyRange range) => range.Min + random.Next(range.Max - range.Min + 1);

    static string Schema(string id, int properties)
    {
        var schema = new StringBuilder();
        schema.Append(CultureInfo.InvariantCulture, $"{{\"type\":\"object\",\"title\":\"{id}\",\"properties\":{{");
        for (var index = 0; index < properties; index++)
        {
            if (index > 0)
            {
                schema.Append(',');
            }

            schema.Append(CultureInfo.InvariantCulture, $"\"p{index}\":{{\"type\":\"string\"}}");
        }

        return schema.Append("}}").ToString();
    }
}
