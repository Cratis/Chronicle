// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Globalization;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sinks;

namespace Cratis.Chronicle.Projections.Engine;

/// <summary>
/// Carries one fold event's raw parent candidates through key resolution without changing null-sink behavior.
/// </summary>
/// <param name="sequence">The sequence used by the fold.</param>
internal sealed class FoldParentHistorySink(IEventSequenceStorage sequence) : NullSink
{
    readonly IEventSequenceStorage _sequence = sequence;
    Dictionary<(EventSourceId Source, string Types, EventSequenceNumber From, EventSequenceNumber UpTo), AppendedEvent?>? _candidates;

    /// <summary>
    /// Reads the latest candidate for the exact bounds, reusing only raw results within the current fold event.
    /// </summary>
    /// <param name="sequence">The sequence to read.</param>
    /// <param name="sink">The key resolver's sink.</param>
    /// <param name="source">The parent event source.</param>
    /// <param name="types">The accepted event types.</param>
    /// <param name="from">The window start.</param>
    /// <param name="upTo">The inclusive upper bound.</param>
    /// <returns>The raw candidate, or null when storage has no match.</returns>
    internal static Task<AppendedEvent?> ReadCandidate(IEventSequenceStorage sequence, ISink sink, EventSourceId source, EventTypeId[] types, EventSequenceNumber from, EventSequenceNumber upTo) =>
        sink is FoldParentHistorySink memo && ReferenceEquals(memo._sequence, sequence)
            ? memo.ReadOnce(source, types, from, upTo)
            : ReadStorage(sequence, source, types, from, upTo);

    static async Task<AppendedEvent?> ReadStorage(IEventSequenceStorage sequence, EventSourceId source, EventTypeId[] types, EventSequenceNumber from, EventSequenceNumber upTo)
    {
        var history = await sequence.GetInstancesOfAnyInRange([source], types, from, upTo);
        return history.TryGetValue(source, out var candidates) && candidates.Count > 0 ? candidates[^1] : null;
    }

    static AppendedEvent? Copy(AppendedEvent? candidate)
    {
        // Metadata is read-only in key resolution and release. Isolate the raw payload, preserving array type.
        // Unknown payload shapes bypass reuse.
        return candidate is not null && TryCopyObject(candidate.Content, out var content) ? candidate with { Content = content } : null;
    }

    static bool TryCopyObject(ExpandoObject source, out ExpandoObject copy)
    {
        copy = new();
        var fields = (IDictionary<string, object?>)copy;
        foreach (var (key, value) in source)
        {
            if (!TryCopyValue(value, out var field)) return false;
            fields.Add(key, field);
        }
        return true;
    }

    static bool TryCopyArray(object?[] source, out object?[] copy)
    {
        copy = new object?[source.Length];
        for (var i = 0; i < source.Length; i++)
        {
            if (!TryCopyValue(source[i], out copy[i])) return false;
        }
        return true;
    }

    static bool TryCopyValue(object? value, out object? copy)
    {
        switch (value)
        {
            case ExpandoObject obj:
                var copiedObject = TryCopyObject(obj, out var fields);
                copy = fields;
                return copiedObject;
            case object?[] array when array.GetType() == typeof(object[]):
                var copiedArray = TryCopyArray(array, out var items);
                copy = items;
                return copiedArray;
            default:
                copy = value;
                return value is null or string || value.GetType().IsPrimitive || value is decimal or Guid or DateTime or DateTimeOffset;
        }
    }

    async Task<AppendedEvent?> ReadOnce(EventSourceId source, EventTypeId[] types, EventSequenceNumber from, EventSequenceNumber upTo)
    {
        var signature = string.Concat(types.Select(type => type.Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)
            .Select(type => string.Create(CultureInfo.InvariantCulture, $"{type.Length}:{type}")));
        var key = (source, signature, from, upTo);
        _candidates ??= [];
        if (_candidates.TryGetValue(key, out var cached))
        {
            // The snapshot was made by Copy, so the payload is known to be copyable.
            return Copy(cached);
        }

        var candidate = await ReadStorage(_sequence, source, types, from, upTo);
        var snapshot = Copy(candidate);
        if (candidate is null || snapshot is not null)
        {
            _candidates.Add(key, snapshot);
        }
        return candidate;
    }
}
