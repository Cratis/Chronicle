// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Occurrences;

/// <summary>
/// The claim-relevant state of a trigger, read without payloads or terminal history.
/// </summary>
/// <param name="Claimable">The number of occurrences claimable at the read instant.</param>
/// <param name="NextWake">The earliest future instant at which more work becomes claimable, or null when none is scheduled.</param>
public record OccurrenceWakeState(int Claimable, DateTimeOffset? NextWake)
{
    /// <summary>
    /// Computes the wake state from a trigger's non-terminal occurrences.
    /// </summary>
    /// <param name="occurrences">The occurrences; terminal rows are ignored.</param>
    /// <param name="now">The kernel instant.</param>
    /// <returns>The wake state.</returns>
    public static OccurrenceWakeState From(IEnumerable<Occurrence> occurrences, DateTimeOffset now)
    {
        var claimable = 0;
        DateTimeOffset? next = null;
        foreach (var occurrence in occurrences)
        {
            DateTimeOffset? at = occurrence.State switch
            {
                OccurrenceState.Pending => occurrence.NextAttempt,
                OccurrenceState.Leased => occurrence.LeaseExpiry,
                _ => null
            };

            if (occurrence.State is not (OccurrenceState.Pending or OccurrenceState.Leased))
            {
                continue;
            }

            if (at is null || at <= now)
            {
                claimable++;
            }
            else if (next is null || at < next)
            {
                next = at;
            }
        }

        return new(claimable, next);
    }
}
