// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using System.Runtime.CompilerServices;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks;

/// <summary>
/// Publishes the retained bulk state across MongoDB sinks on the kernel meter.
/// </summary>
internal sealed class BulkStateCacheMetrics
{
    /// <summary>Number of cached state entries.</summary>
    internal const string Entries = "cratis.chronicle.mongodb.sink.bulk_state_cache.entries";

    /// <summary>Estimated bytes retained by cached state entries.</summary>
    internal const string EstimatedBytes = "cratis.chronicle.mongodb.sink.bulk_state_cache.estimated_bytes";

    static readonly ConditionalWeakTable<Meter, Lazy<BulkStateCacheMetrics>> _byMeter = new();

    readonly ConditionalWeakTable<Sink, BulkStateCacheUsage> _sinks = new();

    BulkStateCacheMetrics(Meter meter)
    {
        meter.CreateObservableGauge(Entries, () => Sum(static usage => usage.Entries), "{entry}", "Bulk state cache entries retained across MongoDB sinks");
        meter.CreateObservableGauge(EstimatedBytes, () => Sum(static usage => usage.EstimatedBytes), "By", "Estimated bytes retained by MongoDB sink bulk state caches");
    }

    /// <summary>Gets the shared gauges for a kernel meter.</summary>
    /// <param name="meter">The kernel meter, if available.</param>
    /// <returns>The gauges, or null when there is no meter.</returns>
    internal static BulkStateCacheMetrics? For(Meter? meter) =>
        meter is null ? null : _byMeter.GetValue(meter, static meter => new(() => new(meter))).Value;

    /// <summary>Includes a sink without extending its lifetime.</summary>
    /// <param name="sink">The sink to observe.</param>
    /// <param name="usage">The sink's cache usage.</param>
    internal void Register(Sink sink, BulkStateCacheUsage usage) => _sinks.Add(sink, usage);

    /// <summary>Stops including a disposed sink.</summary>
    /// <param name="sink">The disposed sink.</param>
    internal void Unregister(Sink sink) => _sinks.Remove(sink);

    long Sum(Func<BulkStateCacheUsage, long> measure)
    {
        var total = 0L;
        foreach (var (_, usage) in _sinks)
        {
            total += measure(usage);
        }

        return total;
    }
}
