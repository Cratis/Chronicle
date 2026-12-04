// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Diagnostics.Load;

/// <summary>
/// Keeps a bounded set of pending operations visible in the metric for each grain type and event store.
/// </summary>
/// <param name="timeProvider">The clock used to retain idle series across scrapes.</param>
internal sealed class PendingOperationBuckets(TimeProvider timeProvider)
{
    const int MaxExportedOperations = 32;
    static readonly TimeSpan _exportHoldPeriod = TimeSpan.FromMinutes(10);
    static readonly Operation _other = new("other", "other");
    static readonly Dictionary<Operation, int> _emptyCounts = [];

    readonly Lock _lock = new();
    readonly Dictionary<KernelLoad.Key, Dictionary<Operation, Bucket>> _exported = [];

    /// <summary>
    /// Exports current counts, retaining idle series and grouping any remaining operations into one series per key.
    /// </summary>
    /// <param name="countsByKey">Exact counts by grain type, event store and operation.</param>
    /// <returns>The measurements to publish for this scrape.</returns>
    internal IReadOnlyList<Sample> Export(Dictionary<KernelLoad.Key, Dictionary<Operation, int>> countsByKey)
    {
        lock (_lock)
        {
            var now = timeProvider.GetTimestamp();
            foreach (var key in countsByKey.Keys)
            {
                if (!_exported.ContainsKey(key))
                {
                    _exported.Add(key, []);
                }
            }

            var samples = new List<Sample>();
            foreach (var (key, buckets) in _exported.ToArray())
            {
                ExportKey(samples, key, buckets, countsByKey.GetValueOrDefault(key) ?? _emptyCounts, now);
            }

            return samples;
        }
    }

    void ExportKey(List<Sample> samples, KernelLoad.Key key, Dictionary<Operation, Bucket> buckets, Dictionary<Operation, int> counts, long now)
    {
        UpdateExisting(buckets, counts, now);
        AdmitNew(buckets, counts, now);
        RecordSamples(samples, key, buckets, counts);
        if (buckets.Count == 0)
        {
            _exported.Remove(key);
        }
    }

    static void AdmitNew(Dictionary<Operation, Bucket> buckets, Dictionary<Operation, int> counts, long now)
    {
        foreach (var (operation, count) in counts.OrderByDescending(_ => _.Value)
                     .ThenBy(_ => _.Key.Method, StringComparer.Ordinal).ThenBy(_ => _.Key.Caller, StringComparer.Ordinal))
        {
            if (buckets.ContainsKey(operation))
            {
                continue;
            }

            if (buckets.Count == MaxExportedOperations)
            {
                var weakest = buckets.MinBy(_ => (counts.GetValueOrDefault(_.Key), _.Value.LastSeen)).Key;
                if (count <= counts.GetValueOrDefault(weakest))
                {
                    break;
                }

                buckets.Remove(weakest);
            }

            buckets.Add(operation, new(now, null));
        }
    }

    static void RecordSamples(List<Sample> samples, KernelLoad.Key key, Dictionary<Operation, Bucket> buckets, Dictionary<Operation, int> counts)
    {
        foreach (var operation in buckets.Keys)
        {
            samples.Add(new(key, operation, counts.GetValueOrDefault(operation)));
        }

        var other = counts.Where(_ => !buckets.ContainsKey(_.Key)).Sum(_ => _.Value);
        if (other > 0)
        {
            samples.Add(new(key, _other, other));
        }
    }

    void UpdateExisting(Dictionary<Operation, Bucket> buckets, Dictionary<Operation, int> counts, long now)
    {
        foreach (var (operation, bucket) in buckets.ToArray())
        {
            if (counts.ContainsKey(operation))
            {
                buckets[operation] = new(now, null);
            }
            else if (bucket.IdleSince is { } idle && timeProvider.GetElapsedTime(idle, now) >= _exportHoldPeriod)
            {
                buckets.Remove(operation);
            }
            else if (bucket.IdleSince is null)
            {
                buckets[operation] = bucket with { IdleSince = now };
            }
        }
    }

    internal readonly record struct Operation(string Method, string Caller);

    internal readonly record struct Sample(KernelLoad.Key Key, Operation Operation, int Count);

    readonly record struct Bucket(long LastSeen, long? IdleSince);
}
