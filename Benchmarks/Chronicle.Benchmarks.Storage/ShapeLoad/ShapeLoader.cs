// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Text;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Loads the deterministic prefix of each selected catalog namespace through real storage.</summary>
/// <param name="host">The provider's shape capability.</param>
/// <param name="plan">The selected limits.</param>
/// <param name="catalog">The generated catalog.</param>
internal sealed class ShapeLoader(IShapeLoadHost host, ShapeLoadPlan plan, ShapeCatalog catalog)
{
    const int MaxBatchEvents = 500;
    const int MaxBatchBytes = 4 * 1024 * 1024;

    readonly ShapeEventTypes _types = new(catalog);
    readonly ShapeEvents _source = new(catalog, ShapeEvents.DefaultSeed);
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());

    /// <summary>Loads namespaces serially, checking the persisted tail and measuring their footprints.</summary>
    /// <param name="host">The provider's shape capability.</param>
    /// <param name="plan">The selected limits.</param>
    /// <param name="catalog">The generated catalog.</param>
    /// <returns>The measured namespaces.</returns>
    public static Task<ShapeLoadResult> Load(IShapeLoadHost host, ShapeLoadPlan plan, ShapeCatalog catalog) => new ShapeLoader(host, plan, catalog).Load();

    static bool BatchIsFull(int count, int bytes, int eventBytes) => count switch
    {
        MaxBatchEvents => true,
        0 => false,
        _ => bytes + eventBytes > MaxBatchBytes
    };

    static async Task Flush(ShapeTarget target, List<EventToAppendToStorage> batch)
    {
        RunBudget.Current.ThrowIfExpired();
        var result = await target.Storage.AppendMany(batch).WaitAsync(RunBudget.Current.Token);
        if (!result.IsSuccess) throw new InvalidOperationException($"Loading {target.Namespace} failed at sequence number {batch[0].SequenceNumber}.");
        batch.Clear();
    }

    async Task<ShapeLoadResult> Load()
    {
        var targets = new List<ShapeTarget>(plan.Namespaces);
        var results = new List<ShapeNamespaceResult>(plan.Namespaces);
        foreach (var index in plan.NamespaceIndexes)
        {
            RunBudget.Current.ThrowIfExpired();
            var target = host.CreateShapeSequence(catalog.Namespaces[index], _types);
            targets.Add(target);
            var prefix = _source.ForNamespace(index).Take(plan.EventsPerNamespace);
            results.Add(await LoadNamespace(target, prefix));
        }
        return new(results, targets);
    }

    async Task<ShapeNamespaceResult> LoadNamespace(ShapeTarget target, IEnumerable<ShapeEvent> prefix)
    {
        var count = plan.EventsPerNamespace;
        var stopwatch = Stopwatch.StartNew();
        var batch = new List<EventToAppendToStorage>(MaxBatchEvents);
        var batchBytes = 0;
        var bytes = 0L;
        var namedTags = 0L;
        foreach (var item in prefix)
        {
            var length = Encoding.UTF8.GetByteCount(item.Content);
            if (BatchIsFull(batch.Count, batchBytes, length))
            {
                await Flush(target, batch);
                batchBytes = 0;
            }

            var schema = await _types.GetFor(item.EventTypeId, item.EventTypeGeneration);
            batch.Add(ShapeEventMapping.ToAppend(item, schema.Schema, _converter));
            batchBytes += length;
            bytes += length;
            namedTags += item.NamedTags.Count;
        }

        if (batch.Count > 0) await Flush(target, batch);
        var elapsed = stopwatch.Elapsed;
        var tail = (await target.Storage.GetTailSequenceNumber().WaitAsync(RunBudget.Current.Token)).Value;
        if (tail != (ulong)(count - 1)) throw new InvalidOperationException($"{target.Namespace} persisted tail {tail}, expected {count - 1}.");

        var size = await host.MeasureSize(target);

        // Replay the same deterministic prefix for the synchronous digest without retaining loaded payloads.
        var digest = ShapeDigest.Of(prefix.Select(item =>
        {
            RunBudget.Current.ThrowIfExpired();
            return item;
        }));
        return new(target.Namespace, target.Location, count, tail, bytes, namedTags, elapsed.TotalSeconds, size.DataBytes, size.IndexBytes, size.Source, digest);
    }
}
