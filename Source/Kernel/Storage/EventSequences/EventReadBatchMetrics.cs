// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Records the number of events handed out per storage read batch with bounded dimensions.
/// </summary>
/// <param name="meter">The meter to record on.</param>
internal sealed class EventReadBatchMetrics(Meter meter)
{
    /// <summary>The MongoDB storage kind.</summary>
    internal const string MongoDB = "mongodb";

    /// <summary>The SQL storage kind.</summary>
    internal const string Sql = "sql";

    /// <summary>The fallback for an unknown read operation.</summary>
    internal const string Other = "other";

    static readonly Meter _meter = new(WellKnown.MeterName);
    readonly Histogram<int> _batchEvents = meter.CreateHistogram<int>(
        WellKnownMetricNames.StorageEventReadBatchEvents,
        WellKnownMetricNames.StorageEventReadBatchEventsUnit,
        "Events handed out per storage read batch");

    /// <summary>Gets the shared kernel recorder.</summary>
    internal static EventReadBatchMetrics Kernel { get; } = new(_meter);

    /// <summary>Records a nonempty batch read from a supported storage kind.</summary>
    /// <param name="operation">The operation that opened the cursor.</param>
    /// <param name="storageKind">The storage kind that produced the batch.</param>
    /// <param name="events">The number of events in the batch.</param>
    internal void Record(string operation, string storageKind, int events)
    {
        if (events <= 0 || storageKind is not (MongoDB or Sql)) return;

        var tags = new TagList
        {
            { WellKnownTelemetryAttributes.StorageReadOperation, NormalizeOperation(operation) },
            { WellKnownTelemetryAttributes.StorageKind, storageKind }
        };
        _batchEvents.Record(events, tags);
    }

    static string NormalizeOperation(string operation) => operation switch
    {
        nameof(IEventSequenceStorage.GetFromSequenceNumber) or
        nameof(IEventSequenceStorage.GetFromSequenceNumberWithHistory) or
        nameof(IEventSequenceStorage.GetWindow) or
        nameof(IEventSequenceStorage.GetRange) or
        nameof(IEventSequenceStorage.GetRangeWithHistory) or
        nameof(IEventSequenceStorage.ReadBackAppend) or
        nameof(IEventSequenceStorage.GetEventsWithLimit) or
        nameof(IEventSequenceStorage.GetPage) => operation,
        _ => Other
    };
}
