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
    public static OccurrenceWakeState From(IEnumerable<Occurrence> occurrences, DateTimeOffset now) =>
        From(occurrences.Select(occurrence => (occurrence.State, occurrence.LeaseExpiry, occurrence.NextAttempt)), now);

    /// <summary>
    /// Computes the wake state from live delivery facts only.
    /// </summary>
    /// <param name="facts">The state, lease expiry and next attempt of each occurrence; terminal rows are ignored.</param>
    /// <param name="now">The kernel instant.</param>
    /// <returns>The wake state.</returns>
    public static OccurrenceWakeState From(IEnumerable<(OccurrenceState State, DateTimeOffset? LeaseExpiry, DateTimeOffset? NextAttempt)> facts, DateTimeOffset now)
    {
        var claimable = 0;
        DateTimeOffset? next = null;
        foreach (var (state, leaseExpiry, nextAttempt) in facts)
        {
            if (state is not (OccurrenceState.Pending or OccurrenceState.Leased))
            {
                continue;
            }

            // A leased row with no expiry is never claimable; a pending row with no schedule is claimable now.
            var claimableNow = state == OccurrenceState.Pending ? nextAttempt is null || nextAttempt <= now : leaseExpiry is { } expiry && expiry <= now;
            var at = state == OccurrenceState.Pending ? nextAttempt : leaseExpiry;
            if (claimableNow)
            {
                claimable++;
            }
            else if (at is { } future && (next is null || future < next))
            {
                next = future;
            }
        }

        return new(claimable, next);
    }
}
