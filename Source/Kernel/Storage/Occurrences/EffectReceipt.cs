// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.Occurrences;

/// <summary>
/// An immutable, first-writer-wins effect receipt. Response is verbatim JSON, without personal data.
/// </summary>
/// <param name="Id">The effect identity hash prefixed with effect:.</param>
/// <param name="Lease">The token that wrote this receipt.</param>
/// <param name="Outcome">The recorded outcome.</param>
/// <param name="EventSequenceId">The appended sequence, if any.</param>
/// <param name="FirstSequenceNumber">The first appended slot, if any.</param>
/// <param name="LastSequenceNumber">The last appended slot, if any.</param>
/// <param name="Reasons">The refusal reasons.</param>
/// <param name="Response">The opaque JSON response, at most 64 KiB UTF-8.</param>
/// <param name="RecordedAt">The recording instant.</param>
public record EffectReceipt(
    string Id,
    LeaseToken Lease,
    EffectOutcome Outcome,
    Cratis.Chronicle.Concepts.EventSequences.EventSequenceId? EventSequenceId,
    Cratis.Chronicle.Concepts.Events.EventSequenceNumber? FirstSequenceNumber,
    Cratis.Chronicle.Concepts.Events.EventSequenceNumber? LastSequenceNumber,
    IReadOnlyList<string> Reasons,
    string? Response,
    DateTimeOffset RecordedAt)
{
    /// <summary>
    /// Checks whether the appended range contains any of the selected events in its destination sequence.
    /// </summary>
    /// <param name="selected">Selected sequence numbers, sorted in ascending order within each sequence.</param>
    /// <returns>Whether the selection intersects the appended range.</returns>
    /// <exception cref="InvalidEffectReceipt">The appended receipt has no valid destination or event range.</exception>
    public bool CoversAny(IReadOnlyDictionary<EventSequenceId, ulong[]> selected)
    {
        if (Outcome != EffectOutcome.Appended)
        {
            return false;
        }

        if (EventSequenceId is null || FirstSequenceNumber is not { IsActualValue: true } first ||
            LastSequenceNumber is not { IsActualValue: true } last || last.Value < first.Value)
        {
            throw new InvalidEffectReceipt("An appended effect receipt must name its destination sequence and a valid range.");
        }

        // Ignores case because some databases do too: there, ids that differ only in case name the same sequence.
        return selected.Any(sequence =>
            string.Equals(sequence.Key.Value, EventSequenceId.Value, StringComparison.OrdinalIgnoreCase) &&
            AnyInRange(sequence.Value, first.Value, last.Value));
    }

    static bool AnyInRange(ulong[] numbers, ulong first, ulong last)
    {
        var index = Array.BinarySearch(numbers, first);
        return index >= 0 || (~index < numbers.Length && numbers[~index] <= last);
    }
}
