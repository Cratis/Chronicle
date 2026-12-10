// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Represents the outcome of asking an observer to replay for a definition change.
/// </summary>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Observation.DefinitionChangeReplayOutcome")]
public enum DefinitionChangeReplayOutcome
{
    /// <summary>
    /// A replay for the change was started or resumed.
    /// </summary>
    Started = 0,

    /// <summary>
    /// A replay for the change was already running; nothing was started.
    /// </summary>
    AlreadyReplayingThisChange = 1,

    /// <summary>
    /// The observer is not subscribed as the caller expects; nothing was started or stopped.
    /// </summary>
    SubscriptionDoesNotMatch = 2,

    /// <summary>
    /// The observer cannot be replayed, because it is retired, removed or not replayable.
    /// </summary>
    NotReplayable = 3,

    /// <summary>
    /// The replay was refused, for instance for a global projection.
    /// </summary>
    Refused = 4,

    /// <summary>
    /// A replay for an earlier definition has been stopped and deleted but is still draining; nothing was started.
    /// Ask again once it has gone.
    /// </summary>
    ReplacingEarlierReplay = 5
}
