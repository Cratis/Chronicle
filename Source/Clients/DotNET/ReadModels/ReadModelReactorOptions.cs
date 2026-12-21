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
    /// than dropping work, for at most <see cref="PendingInvocationsWaitTimeout"/>. Stopping the reactors discards queued
    /// work and releases blocked producers.
    /// </summary>
    /// <remarks>
    /// A blocked OnNext also holds back every other subscriber of the same read model type. A handler must therefore not
    /// wait for a later change of a read model that read model reactors watch: while the queue is full that change cannot
    /// arrive until the wait times out.
    /// </remarks>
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

    /// <summary>
    /// Gets or sets how long the watch or materialized observation's OnNext call waits for room when the pending queue
    /// is full. Defaults to 30 seconds. When the wait times out, the invocation is admitted above
    /// <see cref="MaxPendingInvocations"/> and a warning is logged once until the queue falls below the limit again.
    /// Set it to <see cref="Timeout.InfiniteTimeSpan"/> to wait without a limit.
    /// </summary>
    /// <remarks>
    /// The timeout keeps a handler that waits for a later change of a watched read model from deadlocking the reactors
    /// when the queue is full. Such a handler still stalls every change of that read model type until the timeout passes.
    /// </remarks>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the value is not positive and not <see cref="Timeout.InfiniteTimeSpan"/>.</exception>
    public TimeSpan PendingInvocationsWaitTimeout
    {
        get;
        set
        {
            if (value != Timeout.InfiniteTimeSpan && (value <= TimeSpan.Zero || value.TotalMilliseconds > int.MaxValue))
            {
                throw new ArgumentOutOfRangeException(nameof(value), value, "The wait timeout must be positive, at most int.MaxValue milliseconds, or infinite.");
            }

            field = value;
        }
    } = TimeSpan.FromSeconds(30);
}
