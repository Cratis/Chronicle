// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the outcome of asking an observer to replay, now or when it can.
/// </summary>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.ReplayRequestOutcome")]
public enum ReplayRequestOutcome
{
    /// <summary>
    /// A replay was started or resumed, or one is already running.
    /// </summary>
    Started = 0,

    /// <summary>
    /// The request is stored; the replay starts when the observer is subscribed and not quarantined.
    /// </summary>
    Pending = 1,

    /// <summary>
    /// The observer has no stored state here; nothing was stored, as there is nothing to replay.
    /// </summary>
    NeverObserved = 2,

    /// <summary>
    /// The observer cannot be replayed, or cannot wait for a replay; nothing was stored.
    /// </summary>
    Refused = 3
}
