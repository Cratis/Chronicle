// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Observation.Jobs;

/// <content>
/// Detects that a replay job was replaced by a newer replay, by the ownership epoch it was stamped with. A job without
/// an epoch (persisted before epochs, or started while claims were untrusted) cannot be judged and keeps the
/// creation-order behavior. A replaced job ends before it dispatches any step.
/// </content>
public partial class ReplayObserver
{
    bool _replaced;

    static bool IsReplacedIn(ReplayObserverRequest request, ObserverState? state) =>
        request.OwnershipEpoch is not null && state?.ObserverWideClaim is not null && ObserverJobScope.IsObsolete(request, state);

    bool IsReplacedIn(ObserverState? state) => IsReplacedIn(Request, state);

    Task<ObserverState?> ObserverStateForFence() => ObserverStateForFence(Request.ObserverKey);

    async Task<ObserverState?> ObserverStateForFence(ObserverKey observerKey)
    {
        try
        {
            return await GrainFactory.GetGrain<IObserver>(observerKey).GetState();
        }
        catch (Exception exception)
        {
            logger.CouldNotCheckForReplacement(exception);
            return null;
        }
    }

    /// <summary>
    /// Ends the start of a replaced job. Throwing here fails the job before any step is dispatched, and a failed job
    /// is never completed, so nothing it does can finalize, abandon or report on the replacement's replay.
    /// </summary>
    /// <exception cref="ReplayJobReplaced">Thrown when a newer replay holds the observer.</exception>
    async Task EnsureNotReplaced()
    {
        if (IsReplacedIn(await ObserverStateForFence()))
        {
            _replaced = true;
            logger.ReplacedReplaySkipsStart(JobId, Request.ObserverKey.ObserverId);
            throw new ReplayJobReplaced(JobId);
        }
    }
}
