// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Captures;

/// <summary>
/// Stores a poll capture's uncommitted target and append inputs as a separate observation.
/// </summary>
internal sealed class CapturePendingCycle
{
    const string MetadataKey = "";

    /// <summary>
    /// Initializes a new instance of the <see cref="CapturePendingCycle"/> class.
    /// </summary>
    /// <param name="id">The identity of the cycle.</param>
    /// <param name="eventTypes">The resolved event types, or null for a legacy pending cycle.</param>
    internal CapturePendingCycle(Guid id, Dictionary<EventTypeId, EventType>? eventTypes)
    {
        Id = id;
        EventTypes = eventTypes;
    }

    /// <summary>
    /// Gets the identity of this cycle.
    /// </summary>
    internal Guid Id { get; }

    /// <summary>
    /// Gets the event types resolved for this cycle, or null for a legacy pending cycle.
    /// </summary>
    internal Dictionary<EventTypeId, EventType>? EventTypes { get; }

    /// <summary>
    /// Derives the observation id for a pending cycle, distinct from the capture and its namespace observations.
    /// </summary>
    /// <param name="captureId">The id of the capture.</param>
    /// <returns>The id of the pending observation.</returns>
    internal static CaptureId IdFor(CaptureId captureId)
    {
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"pending-cycle/{captureId.Value:N}"));
        return new CaptureId(new Guid(hash.AsSpan(0, 16)));
    }

    /// <summary>
    /// Reads the pending target, cycle identity, and resolved event types if the declaration and baseline are unchanged.
    /// </summary>
    /// <param name="pending">The stored pending observation.</param>
    /// <param name="baseline">The current baseline observation.</param>
    /// <param name="declaration">The current capture declaration.</param>
    /// <returns>The stored cycle and target, or null if the cycle cannot be replayed.</returns>
    internal static (CapturePendingCycle Cycle, Dictionary<string, JsonObject> Target)? TryRead(
        CaptureObservation pending,
        CaptureObservation baseline,
        CaptureDeclaration declaration)
    {
        var metadata = pending.Items.FirstOrDefault(item => item.Key.Length == 0);
        if (metadata is null || JsonNode.Parse(metadata.Content) is not JsonObject data)
        {
            return null;
        }

        if (data["declaration"]?.GetValue<string>() != Hash(declaration.Value) ||
            data["baseline"]?.GetValue<string>() != Fingerprint(baseline))
        {
            return null;
        }

        if (!Guid.TryParseExact(data["cycle"]?.GetValue<string>(), "N", out var cycle))
        {
            return null;
        }

        var target = pending.Items.Where(item => item.Key.Length > 0).ToDictionary(
            item => item.Key,
            item => JsonNode.Parse(item.Content)!.AsObject());
        var eventTypes = data["eventTypes"]?.AsObject()
            .Select(entry => new EventType(entry.Key, entry.Value!["generation"]!.GetValue<uint>(), entry.Value["tombstone"]!.GetValue<bool>()))
            .ToDictionary(type => type.Id);
        return (new CapturePendingCycle(cycle, eventTypes), target);
    }

    /// <summary>
    /// Identifies a captured event across retries of the same cycle.
    /// </summary>
    /// <param name="captureId">The id of the capture.</param>
    /// <param name="cycle">The identity of this cycle.</param>
    /// <param name="appendIndex">The index of the matching append clause.</param>
    /// <param name="itemKey">The key of the changed source item.</param>
    /// <returns>The event's durable idempotency key.</returns>
    internal static IdempotencyKey KeyFor(CaptureId captureId, Guid cycle, int appendIndex, string itemKey) =>
        new($"capture:{captureId.Value:N}:{cycle:N}:{appendIndex}:{Hash(itemKey)}");

    /// <summary>
    /// Creates a write-ahead observation for the target of a cycle before its events are appended.
    /// </summary>
    /// <param name="baseline">The observation before this cycle.</param>
    /// <param name="declaration">The capture declaration used to build the events.</param>
    /// <param name="target">The captured items to commit once the append settles.</param>
    /// <returns>The pending observation to save.</returns>
    internal CaptureObservation Create(CaptureObservation baseline, CaptureDeclaration declaration, IReadOnlyCollection<CaptureObservedItem> target)
    {
        var metadata = new JsonObject
        {
            ["cycle"] = Id.ToString("N"),
            ["baseline"] = Fingerprint(baseline),
            ["declaration"] = Hash(declaration.Value)
        };
        if (EventTypes is not null)
        {
            var types = new JsonObject();
            foreach (var (id, type) in EventTypes)
            {
                types[id.Value] = new JsonObject { ["generation"] = type.Generation.Value, ["tombstone"] = type.Tombstone };
            }

            metadata["eventTypes"] = types;
        }

        return new CaptureObservation(
            IdFor(baseline.Id),
            [
                new CaptureObservedItem(MetadataKey, metadata.ToJsonString()),
                .. target
            ]);
    }

    static string Fingerprint(CaptureObservation baseline)
    {
        var items = new StringBuilder();
        foreach (var item in baseline.Items.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            items.Append(item.Key).Append('\n').Append(item.Content).Append('\n');
        }

        return Hash(items.ToString());
    }

    static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
