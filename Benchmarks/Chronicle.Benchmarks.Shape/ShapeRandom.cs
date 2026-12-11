// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers.Binary;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A stable SplitMix64 stream with explicitly scoped seed derivation.
/// </summary>
/// <param name="seed">The initial SplitMix64 state.</param>
internal sealed class ShapeRandom(ulong seed)
{
    ulong _state = seed;

    /// <summary>
    /// Derives an independent stream from a seed and scope.
    /// </summary>
    /// <param name="seed">The catalog or event seed.</param>
    /// <param name="scope">The name of this stream's scope.</param>
    /// <returns>The scoped stream.</returns>
    internal static ShapeRandom For(ulong seed, string scope) => new(BinaryPrimitives.ReadUInt64LittleEndian(
        SHA256.HashData(Encoding.UTF8.GetBytes($"{seed.ToString(CultureInfo.InvariantCulture)}:{scope}"))));

    /// <summary>
    /// Advances the stream by one SplitMix64 draw.
    /// </summary>
    /// <returns>The next unsigned 64-bit value.</returns>
    internal ulong NextUInt64()
    {
        unchecked
        {
            _state += 0x9E3779B97F4A7C15UL;
            var value = _state;
            value = (value ^ (value >> 30)) * 0xBF58476D1CE4E5B9UL;
            value = (value ^ (value >> 27)) * 0x94D049BB133111EBUL;
            return value ^ (value >> 31);
        }
    }

    /// <summary>
    /// Draws a nonnegative integer by taking the next value modulo the bound.
    /// </summary>
    /// <param name="exclusiveMax">The exclusive upper bound.</param>
    /// <returns>The bounded draw.</returns>
    internal int Next(int exclusiveMax) => (int)(NextUInt64() % (ulong)exclusiveMax);

    /// <summary>
    /// Draws an outcome with a probability expressed in thousandths.
    /// </summary>
    /// <param name="share">The share of accepted draws.</param>
    /// <returns>Whether the draw was accepted.</returns>
    internal bool PerMille(int share) => Next(1000) < share;

    /// <summary>
    /// Shuffles a list in place with Fisher–Yates.
    /// </summary>
    /// <typeparam name="T">The type of values in the list.</typeparam>
    /// <param name="values">The list to shuffle.</param>
    internal void Shuffle<T>(IList<T> values)
    {
        for (var index = values.Count - 1; index > 0; index--)
        {
            var other = Next(index + 1);
            (values[index], values[other]) = (values[other], values[index]);
        }
    }
}
