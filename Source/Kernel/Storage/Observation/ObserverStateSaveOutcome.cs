// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>The possible determinate outcomes of an observer snapshot save.</summary>
public enum ObserverStateSaveOutcome
{
    /// <summary>The snapshot committed.</summary>
    Saved = 0,

    /// <summary>Another event sequence owns the record.</summary>
    OwnedByAnotherSequence = 1,

    /// <summary>The expected revision did not match.</summary>
    RevisionConflict = 2
}
