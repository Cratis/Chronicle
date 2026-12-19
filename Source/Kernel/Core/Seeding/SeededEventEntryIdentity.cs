// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Seeding;

namespace Cratis.Chronicle.Seeding;

/// <summary>
/// Compares seed identity independently of its provenance and tag sequence reference.
/// </summary>
internal sealed class SeededEventEntryIdentity : IEqualityComparer<SeededEventEntry>
{
    /// <summary>
    /// The shared seed identity comparer.
    /// </summary>
    internal static readonly SeededEventEntryIdentity Comparer = new();

    /// <inheritdoc/>
    public bool Equals(SeededEventEntry? x, SeededEventEntry? y) =>
        ReferenceEquals(x, y) ||
        (x is not null &&
         y is not null &&
         x.EventSourceId == y.EventSourceId &&
         x.EventTypeId == y.EventTypeId &&
         SeedRouting.SourceType(x.EventSourceType?.Value) == SeedRouting.SourceType(y.EventSourceType?.Value) &&
         SeedRouting.StreamType(x.EventStreamType?.Value) == SeedRouting.StreamType(y.EventStreamType?.Value) &&
         SeedRouting.StreamId(x.EventStreamId?.Value) == SeedRouting.StreamId(y.EventStreamId?.Value) &&
         string.Equals(x.Content, y.Content, StringComparison.Ordinal) &&
         SameTags(x.Tags, y.Tags));

    /// <inheritdoc/>
    public int GetHashCode(SeededEventEntry obj) =>
        HashCode.Combine(obj.EventSourceId, obj.EventTypeId, obj.Content, DistinctCount(obj.Tags), SeedRouting.SourceType(obj.EventSourceType?.Value), SeedRouting.StreamType(obj.EventStreamType?.Value), SeedRouting.StreamId(obj.EventStreamId?.Value));

    static IReadOnlyList<string> Materialize(IEnumerable<string>? tags) => tags switch
    {
        null => [],
        IReadOnlyList<string> list => list,
        _ => [.. tags]
    };

    static bool SameTags(IEnumerable<string>? x, IEnumerable<string>? y)
    {
        var left = Materialize(x);
        var right = Materialize(y);

        // Set equality (order and repetition do not matter), without building a set per comparison: seed entries carry
        // a handful of tags, so a containment check each way is cheaper than the allocation.
        return AllContainedIn(left, right) && AllContainedIn(right, left);
    }

    static bool AllContainedIn(IReadOnlyList<string> tags, IReadOnlyList<string> others)
    {
        for (var i = 0; i < tags.Count; i++)
        {
            var found = false;
            for (var j = 0; j < others.Count && !found; j++)
            {
                found = string.Equals(tags[i], others[j], StringComparison.Ordinal);
            }

            if (!found) return false;
        }

        return true;
    }

    static int DistinctCount(IEnumerable<string>? tags)
    {
        var list = Materialize(tags);
        var distinct = 0;
        for (var i = 0; i < list.Count; i++)
        {
            var seenBefore = false;
            for (var j = 0; j < i && !seenBefore; j++)
            {
                seenBefore = string.Equals(list[i], list[j], StringComparison.Ordinal);
            }

            if (!seenBefore) distinct++;
        }

        return distinct;
    }
}
