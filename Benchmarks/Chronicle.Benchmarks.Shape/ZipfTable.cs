// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Samples a finite rank distribution with integer inverse-rank weights.
/// </summary>
internal sealed class ZipfTable
{
    readonly ulong[] _cumulative;

    /// <summary>
    /// Initializes a new instance of the <see cref="ZipfTable"/> class.
    /// </summary>
    /// <param name="count">The number of ranks.</param>
    internal ZipfTable(int count)
    {
        _cumulative = new ulong[count];
        var total = 0UL;
        for (var rank = 0; rank < count; rank++)
        {
            total += 1_000_000UL / (ulong)(rank + 1);
            _cumulative[rank] = total;
        }
    }

    /// <summary>
    /// Finds the rank for a random draw against the cumulative weights.
    /// </summary>
    /// <param name="random">The scoped random stream.</param>
    /// <returns>The zero-based sampled rank.</returns>
    internal int Sample(ShapeRandom random)
    {
        var draw = (random.NextUInt64() % _cumulative[^1]) + 1;
        var lower = 0;
        var upper = _cumulative.Length - 1;
        while (lower < upper)
        {
            var middle = lower + ((upper - lower) / 2);
            if (_cumulative[middle] < draw)
            {
                lower = middle + 1;
            }
            else
            {
                upper = middle;
            }
        }

        return lower;
    }
}
