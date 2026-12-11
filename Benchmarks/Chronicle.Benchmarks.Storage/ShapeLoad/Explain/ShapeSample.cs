// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Execution;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Deterministic predicates drawn from the loaded prefix.</summary>
/// <param name="SourceEvent">Representative frequent source and stream event.</param>
/// <param name="RareType">A least-frequent event type within the prefix.</param>
/// <param name="Mid">Midpoint sequence number.</param>
/// <param name="Last">Last sequence number.</param>
/// <param name="Occurred">A bounded timestamp window.</param>
/// <param name="Tag">A known plain tag.</param>
/// <param name="NamedTag">A known named tag.</param>
internal sealed record ShapeSample(ShapeEvent SourceEvent, EventType RareType, ulong Mid, ulong Last, EventSequenceQueryCriteria Occurred, Tag? Tag, ShapeNamedTag? NamedTag)
{
    /// <summary>Gets a frequent source.</summary>
    internal EventSourceId Source => SourceEvent.EventSourceId;

    /// <summary>Gets the sampled source type.</summary>
    internal EventSourceType SourceType => SourceEvent.EventSourceType;

    /// <summary>Gets the sampled stream.</summary>
    internal EventStreamId Stream => SourceEvent.EventStreamId;

    /// <summary>Gets the sampled stream type.</summary>
    internal EventStreamType StreamType => SourceEvent.EventStreamType;

    /// <summary>Gets a known correlation ID.</summary>
    internal CorrelationId Correlation => SourceEvent.CorrelationId;

    /// <summary>Gets the sampled event-type filters.</summary>
    internal EventType[] Types => [RareType];

    /// <summary>Gets the sampled type IDs.</summary>
    internal EventTypeId[] TypeIds => [RareType.Id];

    /// <summary>Regenerates a sample using the loader's seed and prefix.</summary>
    /// <param name="catalog">The loaded shape catalogue.</param>
    /// <param name="index">The loaded namespace index.</param>
    /// <param name="count">The number of loaded events.</param>
    /// <returns>The query inputs.</returns>
    internal static ShapeSample From(ShapeCatalog catalog, int index, int count)
    {
        var rows = new ShapeEvents(catalog, ShapeEvents.DefaultSeed).ForNamespace(index).Take(count).Select(row =>
        {
            RunBudget.Current.ThrowIfExpired();
            return row with { Content = string.Empty };
        }).ToArray();
        var frequent = rows.GroupBy(row => (row.EventSourceId, row.EventSourceType)).MaxBy(group => group.Count())!;
        var source = frequent.FirstOrDefault(row => !((EventStreamType)row.EventStreamType).IsAll && !((EventStreamId)row.EventStreamId).IsDefault) ?? frequent.First();
        var rare = rows.GroupBy(row => (row.EventTypeId, row.EventTypeGeneration)).MinBy(group => group.Count())!.Key;
        var times = rows.Select(row => row.Occurred).Order().ToArray();
        var tag = rows.SelectMany(row => row.Tags).FirstOrDefault();
        var end = Math.Min(count - 1, (count / 2) + (count / 10));
        return new(
            source,
            new(rare.EventTypeId, rare.EventTypeGeneration),
            (ulong)count / 2,
            (ulong)count - 1,
            new(OccurredFrom: times[count / 2], OccurredTo: times[end].AddTicks(1)),
            tag is null ? null : new(tag),
            rows.SelectMany(row => row.NamedTags).FirstOrDefault());
    }
}
