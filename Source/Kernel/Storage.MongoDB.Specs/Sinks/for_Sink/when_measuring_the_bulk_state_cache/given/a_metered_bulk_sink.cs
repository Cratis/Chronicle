// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.MongoDB.for_MongoDBCommandTelemetry;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_measuring_the_bulk_state_cache.given;

public class a_metered_bulk_sink : for_Sink.given.a_sink_with_gated_bulk_writes
{
    readonly Meter _meter = new(WellKnown.MeterName);
    TelemetryMeasurements _measurements;

    protected double _entries;
    protected double _estimatedBytes;

    private protected override BulkStateCacheMetrics? BulkCacheMetrics => BulkStateCacheMetrics.For(_meter);

    void Establish()
    {
        _holdFirstFlush = false;
        _measurements = new(_meter);
    }

    void Destroy()
    {
        _sink.Dispose();
        _measurements.Dispose();
        _meter.Dispose();
    }

    protected void ObserveCacheUsage()
    {
        _measurements.Clear();
        _measurements.RefreshGauges();
        _entries = _measurements.For(BulkStateCacheMetrics.Entries).Single().Value;
        _estimatedBytes = _measurements.For(BulkStateCacheMetrics.EstimatedBytes).Single().Value;
    }
}
