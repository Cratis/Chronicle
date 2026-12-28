// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using Orleans.Core;
using Orleans.TestKit.Storage;

namespace Cratis.Chronicle.Observation.for_Observer.given;

/// <summary>
/// Observer state storage whose writes can be held in flight until the spec lets them finish.
/// </summary>
public class blockable_observer_state_write : IStorage<ObserverState>, IStorageStats
{
    readonly Lock _completion = new();
    ObserverState _state = new();
    TaskCompletionSource _nextCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);

    public TaskCompletionSource Writing { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public ObserverState State
    {
        get
        {
            return _state;
        }

        set
        {
            _state = value;
            StateChanged?.Invoke(value);
        }
    }

    /// <summary>
    /// Gets or sets what to call when the observer changes its state, before it is written.
    /// </summary>
    public Action<ObserverState>? StateChanged { get; set; }

    public TestStorageStats Stats { get; } = new() { Reads = -1 };
    public string Etag => string.Empty;
    public bool RecordExists { get; private set; }
    public bool Block { get; set; }

    /// <summary>
    /// Gets or sets how many writes pass before <see cref="Block"/> holds one.
    /// </summary>
    public int PassBeforeBlocking { get; set; }

    public int Completed { get; private set; }

    /// <summary>
    /// Gets a task that completes when the next write after this call finishes.
    /// </summary>
    public Task NextCompletion
    {
        get
        {
            lock (_completion)
            {
                return _nextCompletion.Task;
            }
        }
    }

    public Task ReadStateAsync()
    {
        Stats.Reads++;
        return Task.CompletedTask;
    }

    public async Task WriteStateAsync()
    {
        if (Block && PassBeforeBlocking > 0)
        {
            PassBeforeBlocking--;
        }
        else if (Block)
        {
            Writing.TrySetResult();
            await Release.Task;
        }

        RecordExists = true;
        Stats.Writes++;
        Completed++;

        TaskCompletionSource completed;
        lock (_completion)
        {
            completed = _nextCompletion;
            _nextCompletion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }

        completed.TrySetResult();
    }

    public Task ClearStateAsync()
    {
        State = new();
        RecordExists = false;
        Stats.Clears++;
        return Task.CompletedTask;
    }
}
