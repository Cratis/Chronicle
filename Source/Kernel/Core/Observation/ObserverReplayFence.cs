// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Concurrent;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Serializes silo-local replay window changes so a delayed teardown cannot close a replacement's window.
/// </summary>
internal sealed class ObserverReplayFence
{
    readonly ConcurrentDictionary<ObserverKey, Guid> _jobs = new();
    readonly SemaphoreSlim[] _stripes = [.. Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1))];

    /// <summary>
    /// Opens a replay window and records the job that owns it.
    /// </summary>
    /// <param name="observer">The observer and replay job.</param>
    /// <param name="resume">Whether this opens an existing replay.</param>
    /// <param name="open">The work opening the window, which indicates success.</param>
    /// <returns>Awaitable task.</returns>
    internal Task Open(ObserverDetails observer, bool resume, Func<Task<bool>> open) => InTurn(observer.Key, async () =>
    {
        // A late resume is not allowed to rebind a replacement's open window.
        if (resume && _jobs.TryGetValue(observer.Key, out var job) && job != observer.ReplayJobId)
        {
            return false;
        }

        // Beginning can open a window on some handlers before another fails; it is already the new job's window.
        if (!resume) RecordOwner(observer);
        var opened = await open();
        if (opened && resume) RecordOwner(observer);
        return opened;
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
        var mayClose = _jobs.TryGetValue(observer.Key, out var job)
            ? job == observer.ReplayJobId
            : observer.ReplayJobId is null || allowUntracked;
        var result = await close(mayClose);
        if (mayClose) _jobs.TryRemove(observer.Key, out _);
        return result;
    });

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
