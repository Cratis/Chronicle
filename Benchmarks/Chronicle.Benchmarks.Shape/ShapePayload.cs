// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Globalization;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Draws exact-size ASCII JSON payloads from a fixed property template.
/// </summary>
internal sealed class ShapePayload
{
    readonly string[] _prefixes;
    readonly int _overhead;

    /// <summary>
    /// Initializes a new instance of the <see cref="ShapePayload"/> class.
    /// </summary>
    /// <param name="properties">The number of string properties in the payload.</param>
    internal ShapePayload(int properties)
    {
        _prefixes = Enumerable.Range(0, properties)
            .Select(index => string.Create(CultureInfo.InvariantCulture, $"{(index == 0 ? '{' : ',')}\"p{index}\":\""))
            .ToArray();
        _overhead = 1 + _prefixes.Sum(prefix => prefix.Length + 1);
    }

    /// <summary>
    /// Draws a payload size from the weighted buckets and fills the string values.
    /// </summary>
    /// <param name="random">The event random stream.</param>
    /// <param name="buckets">The payload size buckets in draw order.</param>
    /// <returns>The generated JSON text.</returns>
    internal string Draw(ShapeRandom random, ImmutableArray<ShapePayloadBucket> buckets)
    {
        var size = Size(random, buckets);
        var length = Math.Max(size, _overhead + _prefixes.Length);
        return string.Create(length, (Payload: this, Random: random), static (target, state) => state.Payload.Fill(state.Random, target));
    }

    static int Size(ShapeRandom random, ImmutableArray<ShapePayloadBucket> buckets)
    {
        var weight = random.Next(1000);
        foreach (var bucket in buckets)
        {
            if (weight < bucket.WeightPerMille)
            {
                return bucket.MinBytes == bucket.MaxBytes
                    ? bucket.MinBytes
                    : bucket.MinBytes + random.Next(bucket.MaxBytes - bucket.MinBytes);
            }

            weight -= bucket.WeightPerMille;
        }

        throw new InvalidShapeProfile("Payload bucket weights must total 1000.");
    }

    void Fill(ShapeRandom random, Span<char> target)
    {
        var valueLength = (target.Length - _overhead) / _prefixes.Length;
        var extra = (target.Length - _overhead) % _prefixes.Length;
        foreach (var prefix in _prefixes)
        {
            prefix.AsSpan().CopyTo(target);
            target = target[prefix.Length..];
            var length = valueLength + (extra-- > 0 ? 1 : 0);
            target[..length].Fill((char)('a' + random.Next(26)));
            target[length] = '"';
            target = target[(length + 1)..];
        }

        target[0] = '}';
    }
}
