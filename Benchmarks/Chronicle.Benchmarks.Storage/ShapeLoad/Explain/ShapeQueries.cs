// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Storage operations from the binding candidate table.</summary>
internal static class ShapeQueries
{
    /// <summary>Source existence.</summary>
    internal static readonly ShapeQuery HasSource = new("has-source", (s, x) => s.HasEventsFor(x.Source));

    /// <summary>Last matching event for one source.</summary>
    internal static readonly ShapeQuery LastForSource = new("last-for-source", (s, x) => s.TryGetLastInstanceOfAny(x.Source, x.TypeIds));

    /// <summary>Last matching events grouped by source.</summary>
    internal static readonly ShapeQuery LastForSources = new("last-for-sources", (s, x) => s.GetLastInstancesOfAny([x.Source], x.TypeIds));

    /// <summary>Tail of a stream.</summary>
    internal static readonly ShapeQuery StreamTail = new("stream-tail", (s, x) => s.GetTailSequenceNumber(eventStreamId: x.Stream, eventStreamType: x.StreamType));

    /// <summary>First cursor page in a stream.</summary>
    internal static readonly ShapeQuery StreamPage = new("stream-page", (s, x) => Page(s.GetFromSequenceNumber(0, eventStreamType: x.StreamType, eventStreamId: x.Stream)));

    /// <summary>Stream tail restricted to one source.</summary>
    internal static readonly ShapeQuery SourceStreamTail = new("source-stream-tail", (s, x) => s.GetTailSequenceNumber(eventSourceId: x.Source, eventStreamId: x.Stream, eventStreamType: x.StreamType));

    /// <summary>Stream tail restricted to one source and event type.</summary>
    internal static readonly ShapeQuery SourceTypeStreamTail = new("source-type-stream-tail", (s, x) => s.GetTailSequenceNumber(x.Types, x.Source, eventStreamId: x.Stream, eventStreamType: x.StreamType));

    /// <summary>Append-only subject index probe, executed separately.</summary>
    internal static readonly ShapeQuery SubjectAppend = new("subject-append-ab", (_, _) => Task.CompletedTask);

    /// <summary>Tail restricted to a source type.</summary>
    internal static readonly ShapeQuery SourceTypeTail = new("source-type-tail", (s, x) => s.GetTailSequenceNumber(eventSourceType: x.SourceType));

    /// <summary>Cursor page restricted to a source type.</summary>
    internal static readonly ShapeQuery SourceTypePage = new("source-type-cursor", (s, x) => Page(s.GetFromSequenceNumber(0, eventSourceType: x.SourceType)));

    /// <summary>Ad-hoc page restricted to a source type.</summary>
    internal static readonly ShapeQuery SourceTypeQueryPage = new("source-type-page", (s, x) => Page(s.GetPage(new(EventSourceType: x.SourceType), 0, 50)));

    /// <summary>First page without filters.</summary>
    internal static readonly ShapeQuery First = new("first-page", (s, _) => Page(s.GetFromSequenceNumber(0)));

    /// <summary>Page starting midway in the loaded prefix.</summary>
    internal static readonly ShapeQuery Mid = new("mid-page", (s, x) => Page(s.GetFromSequenceNumber(x.Mid)));

    /// <summary>Sequence number range.</summary>
    internal static readonly ShapeQuery Range = new("range", (s, x) => Page(s.GetRange(x.Mid, x.Last)));

    /// <summary>Unfiltered tail.</summary>
    internal static readonly ShapeQuery Tail = new("tail", (s, _) => s.GetTailSequenceNumber());

    /// <summary>Named-tag hydration for the first cursor page.</summary>
    internal static readonly ShapeQuery NamedTagsPage = new("first-page-named-tag-load", (s, _) => Page(s.GetFromSequenceNumber(0)), NamedTags: true);

    /// <summary>Head for one source and event type.</summary>
    internal static readonly ShapeQuery SourceTypeHead = new("source-and-type-head", (s, x) => s.GetHeadSequenceNumber(x.Types, x.Source));

    /// <summary>Next event for one source and event type.</summary>
    internal static readonly ShapeQuery SourceTypeNext = new("source-and-type-next", (s, x) => s.GetNextSequenceNumberGreaterOrEqualThan(x.Mid, x.Types, x.Source));

    /// <summary>Tail restricted to one source.</summary>
    internal static readonly ShapeQuery SourceTail = new("source-tail", (s, x) => s.GetTailSequenceNumber(eventSourceId: x.Source));

    /// <summary>Catch-up page restricted to an event type.</summary>
    internal static readonly ShapeQuery TypePage = new("type-catch-up", (s, x) => Page(s.GetFromSequenceNumber(x.Mid, eventTypes: x.Types)));

    /// <summary>Latest sequence number per matching event type.</summary>
    internal static readonly ShapeQuery TailsByType = new("tails-by-type", (s, x) => s.GetTailSequenceNumbersForEventTypes(x.Types));

    /// <summary>Head restricted to an event type.</summary>
    internal static readonly ShapeQuery TypeHead = new("type-head", (s, x) => s.GetHeadSequenceNumber(x.Types));

    /// <summary>Tail restricted to an event type.</summary>
    internal static readonly ShapeQuery TypeTail = new("type-tail", (s, x) => s.GetTailSequenceNumber(x.Types));

    /// <summary>Cursor page filtered by plain tag.</summary>
    internal static readonly ShapeQuery TagPage = new("tag-page", (s, x) => Page(s.GetFromSequenceNumber(0, tags: [x.Tag!])));

    /// <summary>Count filtered by plain tag.</summary>
    internal static readonly ShapeQuery TagCount = new("tag-count", (s, x) => s.GetCount(tags: [x.Tag!]));

    /// <summary>Ad-hoc page restricted to a correlation ID.</summary>
    internal static readonly ShapeQuery CorrelationPage = new("correlation-page", (s, x) => Page(s.GetPage(new(CorrelationId: x.Correlation), 0, 50)));

    /// <summary>Histogram for a correlation ID.</summary>
    internal static readonly ShapeQuery CorrelationHistogram = new("correlation-histogram", (s, x) => s.GetHistogram(HistogramResolution.Day, new(CorrelationId: x.Correlation)));

    /// <summary>Ad-hoc page within a timestamp window.</summary>
    internal static readonly ShapeQuery OccurredPage = new("occurred-page", (s, x) => Page(s.GetPage(x.Occurred, 0, 50)), OccurredWindow: true);

    /// <summary>Histogram within a timestamp window.</summary>
    internal static readonly ShapeQuery OccurredHistogram = new("occurred-histogram", (s, x) => s.GetHistogram(HistogramResolution.Day, x.Occurred), OccurredWindow: true);

    /// <summary>Bounded parent-history control read.</summary>
    internal static readonly ShapeQuery ParentHistory = new("parent-history", (s, x) => s.GetInstancesOfAnyInRange([x.Source], x.TypeIds, 0, x.Last));

    static async Task Page(Task<IEventCursor> pending)
    {
        using var cursor = await pending;
        await cursor.MoveNext();
    }
}
