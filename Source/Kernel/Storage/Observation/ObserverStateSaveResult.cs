// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>The result of a conditional observer snapshot save.</summary>
public record ObserverStateSaveResult
{
    /// <summary>The snapshot was not written because another sequence owns the record.</summary>
    public static readonly ObserverStateSaveResult OwnedByAnother = new(ObserverStateSaveOutcome.OwnedByAnotherSequence, null);

    /// <summary>The snapshot was not written because the expected revision did not match.</summary>
    public static readonly ObserverStateSaveResult Conflict = new(ObserverStateSaveOutcome.RevisionConflict, null);

    ObserverStateSaveResult(ObserverStateSaveOutcome outcome, ObserverStateRevision? revision) => (Outcome, Revision) = (outcome, revision);

    /// <summary>Gets the outcome of the save.</summary>
    public ObserverStateSaveOutcome Outcome { get; }

    /// <summary>Gets the new revision if the save committed, otherwise null.</summary>
    public ObserverStateRevision? Revision { get; }

    /// <summary>Reports a committed save.</summary>
    /// <param name="revision">The revision written with the snapshot.</param>
    /// <returns>The successful result.</returns>
    public static ObserverStateSaveResult Saved(ObserverStateRevision revision) => new(ObserverStateSaveOutcome.Saved, revision);
}
