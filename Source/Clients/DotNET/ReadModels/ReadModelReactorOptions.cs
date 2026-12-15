// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels;

/// <summary>
/// Represents the options for how the client runs read model reactors.
/// </summary>
public class ReadModelReactorOptions
{
    /// <summary>
    /// Gets or sets the maximum number of concurrent handler invocations per event store.
    /// Invocations for the same model key within a reactor and read model type always run one at a time in arrival order.
    /// Defaults to the processor count.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is less than one.</exception>
    public int MaxConcurrency
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = Environment.ProcessorCount;

    /// <summary>
    /// Gets or sets the maximum number of queued, not-yet-started handler invocations per event store. Defaults to 1000.
    /// When the queue is full, the watch or materialized observation's OnNext call blocks until there is room, rather
    /// than dropping work. Stopping the reactors discards queued work and releases blocked producers.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is less than one.</exception>
    public int MaxPendingInvocations
    {
        get;
        set
        {
            ArgumentOutOfRangeException.ThrowIfNegativeOrZero(value);
            field = value;
        }
    } = 1000;
}
