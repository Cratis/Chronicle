// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad.Explain;

/// <summary>Binding #6562 candidate-to-shape catalogue.</summary>
internal static class IndexCandidates
{
    static readonly StorageProvider[] _mongo = [StorageProvider.Mongo];
    static readonly StorageProvider[] _sql = [StorageProvider.PostgreSql, StorageProvider.Sqlite, StorageProvider.SqlServer];

    /// <summary>Gets the audit rows. D5 uses reader counters and append A/B instead of a Subject reader.</summary>
    internal static IReadOnlyList<IndexCandidate> All { get; } =
    [
        new("D1", CandidateKind.Drop, _mongo, "eventSourceId_eventTypeId", [ShapeQueries.HasSource, ShapeQueries.LastForSource, ShapeQueries.LastForSources]),
        new("D2", CandidateKind.Drop, _mongo, "eventStreamType_eventStreamId", [ShapeQueries.StreamTail, ShapeQueries.StreamPage]),
        new("D3", CandidateKind.Drop, _mongo, "eventSourceId_eventStreamType_eventStreamId", [ShapeQueries.SourceStreamTail]),
        new("D4", CandidateKind.Drop, _mongo, "eventSourceId_eventTypeId_eventStreamType_eventStreamId", [ShapeQueries.SourceTypeStreamTail]),
        new("D5", CandidateKind.Drop, _mongo, "subject_index", [ShapeQueries.SubjectAppend]),
        new("D6", CandidateKind.Drop, _mongo, "eventSourceType", [ShapeQueries.SourceTypeTail, ShapeQueries.SourceTypePage, ShapeQueries.SourceTypeQueryPage]),
        new("D7", CandidateKind.Drop, [StorageProvider.SqlServer, StorageProvider.Sqlite], "IX_{t}_SequenceNumber", [ShapeQueries.First, ShapeQueries.Mid, ShapeQueries.Range, ShapeQueries.Tail]),
        new("D8", CandidateKind.Drop, _sql, "IX_cratis_tags_event", [ShapeQueries.NamedTagsPage]),
        new("D9", CandidateKind.Drop, [StorageProvider.PostgreSql], "IX_{t}_EventSourceId", [ShapeQueries.HasSource, ShapeQueries.SourceTypeHead, ShapeQueries.SourceTypeNext, ShapeQueries.SourceTail]),
        new("A1", CandidateKind.Add, [StorageProvider.PostgreSql, StorageProvider.SqlServer], "(Type, SequenceNumber)", [ShapeQueries.TypePage, ShapeQueries.TailsByType, ShapeQueries.TypeHead, ShapeQueries.TypeTail]),
        new("A2", CandidateKind.Add, _sql, "plain tags / pg_trgm proxy", [ShapeQueries.TagPage, ShapeQueries.TagCount]),
        new("A3", CandidateKind.Add, [StorageProvider.Mongo, .. _sql], "CorrelationId", [ShapeQueries.CorrelationPage, ShapeQueries.CorrelationHistogram]),
        new("A4", CandidateKind.Add, _sql, "Occurred + stream backfill", [ShapeQueries.OccurredPage, ShapeQueries.OccurredHistogram, ShapeQueries.StreamTail])
    ];

    /// <summary>Selects control reads, without any index changes.</summary>
    /// <param name="provider">The fixture engine.</param>
    /// <returns>The control shapes.</returns>
    internal static ShapeQuery[] Controls(StorageProvider provider) => provider == StorageProvider.Mongo
        ? [ShapeQueries.TypePage, ShapeQueries.ParentHistory]
        : [ShapeQueries.ParentHistory];
}
