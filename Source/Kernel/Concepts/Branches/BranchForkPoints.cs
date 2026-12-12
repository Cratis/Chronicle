// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents the fork points of the open branches of one origin, kept sorted so the branches an event of the origin comes
/// after are found without looking at the others.
/// </summary>
/// <param name="forkPoints">The <see cref="BranchForkPoint">fork points</see>, in any order.</param>
public class BranchForkPoints(IEnumerable<BranchForkPoint> forkPoints)
{
    readonly BranchForkPoint[] _sorted = [.. forkPoints.OrderBy(SortKey)];

    /// <summary>
    /// Gets an instance without any branches.
    /// </summary>
    public static BranchForkPoints None { get; } = new([]);

    /// <summary>
    /// Gets every fork point, ordered by fork point.
    /// </summary>
    public IReadOnlyList<BranchForkPoint> All => _sorted;

    /// <summary>
    /// Get the branches an event of the origin comes after, which therefore must not see what the event changes.
    /// </summary>
    /// <param name="eventSequenceNumber">The <see cref="EventSequenceNumber"/> of the event in the origin.</param>
    /// <returns>The <see cref="BranchForkPoint">fork points</see> before the event.</returns>
    public IReadOnlyList<BranchForkPoint> ForkedBefore(EventSequenceNumber eventSequenceNumber)
    {
        if (!eventSequenceNumber.IsActualValue)
        {
            return [];
        }

        var low = 0;
        var high = _sorted.Length;
        while (low < high)
        {
            var middle = low + ((high - low) / 2);
            if (_sorted[middle].IsAfterFork(eventSequenceNumber))
            {
                low = middle + 1;
            }
            else
            {
                high = middle;
            }
        }

        return low == 0 ? [] : _sorted[..low];
    }

    static decimal SortKey(BranchForkPoint forkPoint) =>
        forkPoint.ForkPoint.IsActualValue ? forkPoint.ForkPoint.Value : -1m;
}
