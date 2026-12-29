// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// Formats and compares the claims stored on a read model row.
/// </summary>
internal static class SinkClaims
{
    /// <summary>
    /// The name of the column that holds the claims.
    /// </summary>
    internal const string Column = WellKnownProperties.Claims;

    /// <summary>
    /// Checks whether writes in a mode can be claimed.
    /// </summary>
    /// <param name="mode">The write mode.</param>
    /// <returns>True if the mode supports claims.</returns>
    internal static bool Supports(SinkWriteMode mode) => mode is SinkWriteMode.Always or SinkWriteMode.OnlyWhenAdvancingWatermark;

    /// <summary>
    /// Gets the text that identifies a claim in the stored column.
    /// </summary>
    /// <param name="claim">The claim to format.</param>
    /// <returns>The claim text, including its terminator.</returns>
    internal static string Token(SinkWriteClaim claim)
    {
        var projection = claim.Writer.ProjectionId.Value;
        var sequence = claim.Writer.EventSequenceId.Value;
        var value = claim.Partition.Value;
        var partition = value is IDictionary<string, object?> parts
            ? CompositeKeyEncoding.Encode(parts.OrderBy(part => part.Key, StringComparer.Ordinal)
                .SelectMany(part => new KeyValuePair<string, object?>[] { new("partition", part.Key), new("partition", part.Value) }))
            : CompositeKeyEncoding.Encode([new("partition", value)]);
        var shape = value is IDictionary<string, object?> ? 'c' : 's';
        var owner = Digest(string.Create(CultureInfo.InvariantCulture, $"{projection.Length}:{projection}{sequence.Length}:{sequence}{shape}{partition}"));
        var epoch = claim.ReplayEpoch?.Value.ToString("N") ?? "-";
        var kind = claim.Write.FutureId is { } future ? $"f{Digest(future)}" : claim.Write.Kind;
        return $"{owner}.{claim.SequenceNumber.Value}.{epoch}.{kind};";
    }

    /// <summary>
    /// Gets the claims that a new claim by the same writer and partition replaces: those of earlier events, and those of
    /// the same event in another replay epoch. The claim of a later event stays, so an event that arrives late does not
    /// make a redelivery of the later one look new.
    /// </summary>
    /// <param name="stored">The stored claims, or null when there are none.</param>
    /// <param name="token">The new claim.</param>
    /// <returns>The claims to remove.</returns>
    internal static IEnumerable<string> Stale(string? stored, string token)
    {
        if (stored is null)
        {
            yield break;
        }

        var ownerEnd = token.IndexOf('.');
        var eventEnd = token.LastIndexOf('.');
        var position = Position(token, ownerEnd);
        foreach (var entry in stored.Split(';', StringSplitOptions.RemoveEmptyEntries))
        {
            var sameOwner = entry.AsSpan().StartsWith(token.AsSpan(0, ownerEnd + 1), StringComparison.Ordinal);
            var sameEvent = entry.AsSpan().StartsWith(token.AsSpan(0, eventEnd + 1), StringComparison.Ordinal);
            if (IsMainOrParent(entry) && sameOwner && !sameEvent && Position(entry, ownerEnd) <= position)
            {
                yield return $"{entry};";
            }
        }
    }

    static bool IsMainOrParent(string entry) => entry.EndsWith(".m", StringComparison.Ordinal) || entry.EndsWith(".p", StringComparison.Ordinal);

    static ulong Position(string entry, int ownerEnd)
    {
        var start = ownerEnd + 1;
        return ulong.Parse(entry.AsSpan(start, entry.IndexOf('.', start) - start), NumberStyles.None, CultureInfo.InvariantCulture);
    }

    static string Digest(string value) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(value)));
}
