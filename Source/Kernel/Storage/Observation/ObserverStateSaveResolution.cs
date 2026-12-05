// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>Resolves observer snapshot saves using the tokens from a single verification read.</summary>
public static class ObserverStateSaveResolution
{
    /// <summary>Determines why a guarded save did not match.</summary>
    /// <param name="storedOwner">The owner of the record, or null when missing or unowned.</param>
    /// <param name="stored">The current revision, including the missing-record sentinel.</param>
    /// <param name="owner">The caller's event sequence.</param>
    /// <param name="expected">The caller's expected revision.</param>
    /// <param name="proposed">The revision proposed by the original save attempt.</param>
    /// <returns>A determinate result, or null if the record still qualifies for the save.</returns>
    public static ObserverStateSaveResult? Resolve(
        EventSequenceId? storedOwner,
        ObserverStateRevision stored,
        EventSequenceId owner,
        ObserverStateRevision expected,
        ObserverStateRevision proposed)
    {
        if (stored == proposed) return ObserverStateSaveResult.Saved(proposed);
        if (storedOwner is not null && storedOwner != owner) return ObserverStateSaveResult.OwnedByAnother;
        return ResolveByRevision(stored, expected, proposed);
    }

    /// <summary>Resolves a potentially committed write, regardless of ownership changes after the attempt.</summary>
    /// <param name="stored">The current revision, including the missing-record sentinel.</param>
    /// <param name="expected">The caller's expected revision.</param>
    /// <param name="proposed">The revision proposed by the original save attempt.</param>
    /// <returns>A determinate result, or null when the read is inconclusive.</returns>
    public static ObserverStateSaveResult? ResolveByRevision(
        ObserverStateRevision stored,
        ObserverStateRevision expected,
        ObserverStateRevision proposed)
    {
        if (stored == proposed) return ObserverStateSaveResult.Saved(proposed);
        return stored == expected ? null : ObserverStateSaveResult.Conflict;
    }
}
