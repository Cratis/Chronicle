// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Monads;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Serializes silo-local replay window changes so a delayed teardown cannot close a replacement's window.
/// </summary>
/// <remarks>
/// During rolling upgrades, callers without a job ID can resume or close any window as before.
/// A resume without a job ID leaves any tracked owner in place.
/// </remarks>
internal sealed class ObserverReplayFence
{
    readonly ConcurrentDictionary<ObserverKey, Guid> _jobs = new();
    readonly SemaphoreSlim[] _stripes = [.. Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1))];

    /// <summary>
    /// Opens a replay window and records the job that owns it.
    /// </summary>
    /// <param name="observer">The observer and replay job.</param>
    /// <param name="resume">Whether this opens an existing replay.</param>
    /// <param name="open">The work opening the window and returning the handlers' results.</param>
    /// <param name="validate">Optional validation of the handler results after updating local ownership.</param>
    /// <returns>Awaitable task.</returns>
    internal Task Open(
        ObserverDetails observer,
        bool resume,
        Func<Task<Result<ICanHandleReplayForObserver.Error>[]>> open,
        Action<Result<ICanHandleReplayForObserver.Error>[]>? validate = null) => InTurn(observer.Key, async () =>
    {
        var hasOwner = _jobs.TryGetValue(observer.Key, out var job);
        if (resume && hasOwner && observer.ReplayJobId is Guid callerJobId && job != callerJobId)
        {
            return false;
        }

        // A handler can open the window before it fails. Keep ownership unless all handlers refused to open it.
        if (!resume || observer.ReplayJobId is not null) RecordOwner(observer);
        var results = await open();
        if (resume && !hasOwner && results.All(result => result.TryGetError(out var error) &&
            error is ICanHandleReplayForObserver.Error.CannotHandle or ICanHandleReplayForObserver.Error.CouldNotGetReplayContext))
        {
            _jobs.TryRemove(observer.Key, out _);
        }

        validate?.Invoke(results);
        return true;
    });

    /// <summary>
    /// Runs teardown in the same turn as the comparison with the owner of the local window.
    /// </summary>
    /// <typeparam name="T">The type returned by teardown.</typeparam>
    /// <param name="observer">The observer and replay job.</param>
    /// <param name="close">The work closing the window, told whether it may touch local replay state.</param>
    /// <param name="allowUntracked">Whether normal finalization may recover a persisted window on a restarted silo.</param>
    /// <returns>The teardown result.</returns>
    internal Task<T> Close<T>(ObserverDetails observer, Func<bool, Task<T>> close, bool allowUntracked = false) => InTurn(observer.Key, async () =>
    {
        var mayClose = observer.ReplayJobId is null ||
            (_jobs.TryGetValue(observer.Key, out var job) ? job == observer.ReplayJobId : allowUntracked);
        var result = await close(mayClose);
        if (mayClose) _jobs.TryRemove(observer.Key, out _);
        return result;
    });

    /// <summary>
    /// Runs abandonment, which may also close a window without a tracked owner.
    /// </summary>
    /// <remarks>
    /// A window opened by a caller without a job ID has no tracked owner, yet a job with an ID can finish its removal.
    /// Refusing it would leave this silo writing live events to the abandoned container.
    /// </remarks>
    /// <typeparam name="T">The type returned by abandonment.</typeparam>
    /// <param name="observer">The observer and replay job.</param>
    /// <param name="abandon">The work abandoning the window, told whether it may touch local replay state.</param>
    /// <returns>The abandonment result.</returns>
    internal Task<T> Abandon<T>(ObserverDetails observer, Func<bool, Task<T>> abandon) => Close(observer, abandon, allowUntracked: true);

    void RecordOwner(ObserverDetails observer)
    {
        if (observer.ReplayJobId is Guid job) _jobs[observer.Key] = job;
        else _jobs.TryRemove(observer.Key, out _);
    }

    async Task<T> InTurn<T>(ObserverKey observer, Func<Task<T>> work)
    {
        var gate = _stripes[observer.GetHashCode() & (_stripes.Length - 1)];
        await gate.WaitAsync();
        try
        {
            return await work();
        }
        finally
        {
            gate.Release();
        }
    }
}
