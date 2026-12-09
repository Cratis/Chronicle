// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Runs deliveries for one observer: batches for the same partition run in arrival order, while batches for
/// different partitions run concurrently up to a bound. Barriers wait for everything in flight and hold back
/// everything scheduled after them.
/// </summary>
internal sealed class PartitionedDeliveryScheduler : IDisposable
{
    const string SerialKey = "";

    readonly SemaphoreSlim _slots;
    readonly int _maxPendingDeliveries;
    readonly TimeProvider _timeProvider;
    readonly Dictionary<string, Task> _tails = [];
    readonly Lock _lock = new();
    Task _barrier = Task.CompletedTask;
    volatile bool _stopped;
    int _pending;

    /// <summary>
    /// Initializes a new instance of the <see cref="PartitionedDeliveryScheduler"/> class.
    /// </summary>
    /// <param name="maxConcurrentPartitions">The maximum number of partitions handled at the same time. One is serial.</param>
    /// <param name="maxPendingDeliveries">The maximum number of admitted deliveries that can be rejected.</param>
    /// <param name="timeProvider">The clock for checking delivery deadlines.</param>
    public PartitionedDeliveryScheduler(int maxConcurrentPartitions, int maxPendingDeliveries, TimeProvider timeProvider)
    {
        InvalidMaxConcurrentPartitions.ThrowIfInvalid(maxConcurrentPartitions);
        InvalidMaxConcurrentPartitions.ThrowIfInvalid(maxPendingDeliveries);
        MaxConcurrentPartitions = maxConcurrentPartitions;
        _maxPendingDeliveries = maxPendingDeliveries;
        _timeProvider = timeProvider;
        _slots = new(maxConcurrentPartitions, maxConcurrentPartitions);
    }

    /// <summary>
    /// Gets the default bound: the processor count, capped at eight.
    /// </summary>
    public static int DefaultMaxConcurrentPartitions => Math.Min(Environment.ProcessorCount, 8);

    /// <summary>
    /// Gets the default limit on running and queued rejectable deliveries per observer.
    /// </summary>
    public static int DefaultMaxPendingDeliveries => 256;

    /// <summary>
    /// Gets the maximum number of partitions handled at the same time.
    /// </summary>
    public int MaxConcurrentPartitions { get; }

    /// <summary>
    /// Schedules work for a partition. It runs after earlier work for the same partition and after any barrier.
    /// </summary>
    /// <param name="partition">The partition the work belongs to.</param>
    /// <param name="work">The work to run.</param>
    /// <returns>A task that completes when the work has run or was skipped.</returns>
    public Task Schedule(string partition, Func<Task> work) => Schedule(partition, new DeliveryAttempt(work, null, null));

    /// <summary>
    /// Schedules a delivery after earlier work for its partition and after any barrier, if it can be admitted.
    /// </summary>
    /// <param name="partition">The partition the delivery belongs to.</param>
    /// <param name="attempt">The delivery to admit.</param>
    /// <returns>A task that completes when the delivery has run, was rejected, or was skipped.</returns>
    public Task Schedule(string partition, DeliveryAttempt attempt)
    {
        lock (_lock)
        {
            if (RejectionAtAdmission(attempt) is { } rejection)
            {
                return StartDetached(() => Reject(attempt, rejection));
            }

            var key = MaxConcurrentPartitions == 1 ? SerialKey : partition;
            var previous = _tails.TryGetValue(key, out var tail) ? tail : _barrier;
            var task = StartDetached(() => Run(previous, attempt, useSlot: true));
            _tails[key] = task;
            _ = task.ContinueWith(
                _ =>
                {
                    lock (_lock)
                    {
                        if (_tails.TryGetValue(key, out var current) && current == task)
                        {
                            _tails.Remove(key);
                        }
                    }
                },
                CancellationToken.None,
                TaskContinuationOptions.ExecuteSynchronously,
                TaskScheduler.Default);
            return task;
        }
    }

    /// <summary>
    /// Schedules work that waits for all work in flight and holds back all work scheduled after it.
    /// </summary>
    /// <param name="work">The work to run.</param>
    /// <returns>A task that completes when the work has run or was skipped.</returns>
    public Task ScheduleBarrier(Func<Task> work) => ScheduleBarrier(new DeliveryAttempt(work, null, null));

    /// <summary>
    /// Schedules a delivery as a barrier if it can be admitted.
    /// </summary>
    /// <param name="attempt">The delivery to admit.</param>
    /// <returns>A task that completes when the delivery has run, was rejected, or was skipped.</returns>
    public Task ScheduleBarrier(DeliveryAttempt attempt)
    {
        lock (_lock)
        {
            if (RejectionAtAdmission(attempt) is { } rejection)
            {
                return StartDetached(() => Reject(attempt, rejection));
            }

            var drain = Task.WhenAll(_tails.Values.Append(_barrier).ToArray());
            var task = StartDetached(() => Run(drain, attempt, useSlot: false));
            _barrier = task;
            _tails.Clear();
            return task;
        }
    }

    /// <summary>
    /// Stops the scheduler. Work that has not started is skipped; running work finishes.
    /// </summary>
    public void Stop() => _stopped = true;

    /// <summary>
    /// Waits for all work that is scheduled or running to finish. Failures are not rethrown: draining never throws.
    /// </summary>
    /// <returns>A task that completes when everything scheduled so far has finished.</returns>
    public async Task Drain()
    {
        Task[] pending;
        lock (_lock)
        {
            pending = [.. _tails.Values.Append(_barrier)];
        }

        foreach (var task in pending)
        {
            await task.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        }
    }

    /// <summary>
    /// Stops the scheduler, waits for running work to finish and releases its resources.
    /// </summary>
    /// <returns>A task that completes when the scheduler has drained and been disposed.</returns>
    public async Task DrainAndDispose()
    {
        Stop();
        await Drain();
        Dispose();
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        Stop();
        _slots.Dispose();
    }

    /// <summary>
    /// Starts work without the caller's execution context.
    /// </summary>
    /// <param name="work">The work to start.</param>
    /// <returns>The started work.</returns>
    /// <remarks>
    /// Work is scheduled from whatever context delivered the batch, such as a stream reader started inside an HTTP
    /// request that made the client connect. Handlers must never see that caller's ambient state, for example an
    /// HTTP context accessor pointing at a disposed request, so the work starts with a clean execution context.
    /// </remarks>
    static Task StartDetached(Func<Task> work)
    {
        if (ExecutionContext.IsFlowSuppressed())
        {
            return Task.Run(work);
        }

        Task started;
        var flow = ExecutionContext.SuppressFlow();
        try
        {
            started = Task.Run(work);
        }
        finally
        {
            flow.Undo();
        }

        return started;
    }

    DeliveryRejection? RejectionAtAdmission(DeliveryAttempt attempt)
    {
        if (attempt.Reject is null)
        {
            return null;
        }

        if (_pending >= _maxPendingDeliveries)
        {
            return DeliveryRejection.QueueFull;
        }

        if (IsStale(attempt))
        {
            return DeliveryRejection.Stale;
        }

        _pending++;
        return null;
    }

    bool IsStale(DeliveryAttempt attempt) =>
        attempt.Reject is not null && attempt.StaleAt is { } staleAt && staleAt <= _timeProvider.GetUtcNow();

    async Task Reject(DeliveryAttempt attempt, DeliveryRejection rejection)
    {
        if (_stopped)
        {
            return;
        }

        try
        {
            await attempt.Reject!(rejection);
        }
        catch
        {
            _stopped = true;
            throw;
        }
    }

    async Task Run(Task previous, DeliveryAttempt attempt, bool useSlot)
    {
        var hasSlot = false;
        try
        {
            await previous.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
            if (_stopped)
            {
                return;
            }

            if (IsStale(attempt))
            {
                await Reject(attempt, DeliveryRejection.Stale);
                return;
            }

            if (useSlot)
            {
                await _slots.WaitAsync();
                hasSlot = true;
            }

            await RunOrReject(attempt);
        }
        catch
        {
            _stopped = true;
            throw;
        }
        finally
        {
            if (hasSlot)
            {
                ReleaseSlot();
            }

            ReleasePending(attempt);
        }
    }

    void ReleasePending(DeliveryAttempt attempt)
    {
        if (attempt.Reject is not null)
        {
            lock (_lock)
            {
                _pending--;
            }
        }
    }

    Task RunOrReject(DeliveryAttempt attempt)
    {
        if (_stopped)
        {
            return Task.CompletedTask;
        }

        return IsStale(attempt) ? attempt.Reject!(DeliveryRejection.Stale) : attempt.Work();
    }

    void ReleaseSlot()
    {
        try
        {
            _slots.Release();
        }
        catch (ObjectDisposedException) when (_stopped)
        {
            // Disposed after stopping while this work was still finishing; there is nobody left to wait for the slot.
        }
    }
}
