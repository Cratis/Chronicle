// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Captures;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Captures;

/// <summary>
/// Stores a poll capture's uncommitted target and cycle identity as a separate observation.
/// </summary>
internal static class CapturePendingCycle
{
    const string MetadataKey = "";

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
    /// Fingerprints a baseline independently of the order in which storage returns its items.
    /// </summary>
    /// <param name="baseline">The observation the delta was computed against.</param>
    /// <returns>The hex-encoded baseline fingerprint.</returns>
    internal static string Fingerprint(CaptureObservation baseline)
    {
        var items = new StringBuilder();
        foreach (var item in baseline.Items.OrderBy(item => item.Key, StringComparer.Ordinal))
        {
            items.Append(item.Key).Append('\n').Append(item.Content).Append('\n');
        }

        return Hash(items.ToString());
    }

    /// <summary>
    /// Creates a write-ahead observation for the target of a cycle before its events are appended.
    /// </summary>
    /// <param name="captureId">The id of the capture.</param>
    /// <param name="cycle">The identity of this cycle.</param>
    /// <param name="baselineFingerprint">The fingerprint of the observation before this cycle.</param>
    /// <param name="target">The captured items to commit once the append settles.</param>
    /// <returns>The pending observation to save.</returns>
    internal static CaptureObservation Create(CaptureId captureId, Guid cycle, string baselineFingerprint, IReadOnlyDictionary<string, JsonObject> target)
    {
        var metadata = new JsonObject { ["cycle"] = cycle.ToString("N"), ["baseline"] = baselineFingerprint };
        return new CaptureObservation(
            IdFor(captureId),
            [
                new CaptureObservedItem(MetadataKey, metadata.ToJsonString()),
                .. target.Select(item => new CaptureObservedItem(item.Key, item.Value.ToJsonString()))
            ]);
    }

    /// <summary>
    /// Reads the pending target and cycle identity if the baseline has not advanced.
    /// </summary>
    /// <param name="pending">The stored pending observation.</param>
    /// <param name="baseline">The current baseline observation.</param>
    /// <param name="cycle">The persisted cycle identity.</param>
    /// <param name="target">The persisted target items.</param>
    /// <returns>Whether the pending observation is for the current baseline.</returns>
    internal static bool TryRead(CaptureObservation pending, CaptureObservation baseline, out Guid cycle, out Dictionary<string, JsonObject> target)
    {
        cycle = default;
        target = [];
        var metadata = pending.Items.FirstOrDefault(item => item.Key.Length == 0);
        if (metadata is null || JsonNode.Parse(metadata.Content) is not JsonObject data)
        {
            return false;
        }

        if (data["baseline"]?.GetValue<string>() != Fingerprint(baseline) ||
            !Guid.TryParseExact(data["cycle"]?.GetValue<string>(), "N", out cycle))
        {
            return false;
        }

        target = pending.Items.Where(item => item.Key.Length > 0).ToDictionary(
            item => item.Key,
            item => JsonNode.Parse(item.Content)!.AsObject());
        return true;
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

    static string Hash(string value) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
