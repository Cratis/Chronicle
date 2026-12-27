// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Observation.Jobs;

namespace Cratis.Chronicle.Observation;

public partial class Observer
{
    /// <inheritdoc/>
    public async Task<ReplayRequestOutcome> RequestReplay() =>
        await Replay() != JobId.NotSet || State.RunningState == ObserverRunningState.Replaying
            ? ReplayRequestOutcome.Started
            : ReplayRequestOutcome.Refused;

    /// <summary>
    /// Gets whether a replay job is older than a requested replay. Red proof only: the old code had no such check.
    /// </summary>
    /// <param name="request">The request of the job.</param>
    /// <returns>Always false.</returns>
    internal bool PredatesRequestedReplay(ReplayObserverRequest request) => request is null;
}
