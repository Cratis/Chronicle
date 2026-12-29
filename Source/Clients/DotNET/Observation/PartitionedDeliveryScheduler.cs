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
    readonly LinkedList<ScheduledDelivery> _deliveries = [];
    readonly HashSet<string> _activePartitions = [];
    readonly HashSet<LinkedListNode<ScheduledDelivery>> _pending = [];
    readonly HashSet<Task> _rejections = [];
    readonly Lock _lock = new();
    long _phase;
    bool _stopped;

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
    /// Gets a value indicating whether the scheduler has stopped, which it also does when the stream of its deliveries ends.
    /// </summary>
    public bool IsStopped
    {
        get
        {
            lock (_lock)
            {
                return _stopped;
            }
        }
    }

    /// <summary>
    /// Gets the number of deliveries still linked for ordering, including those in flight.
    /// </summary>
    internal int LinkedDeliveryCount
    {
        get
        {
            lock (_lock)
            {
                return _deliveries.Count;
            }
        }
    }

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
            if (_stopped)
            {
                return Task.CompletedTask;
            }

            if (RejectionAtAdmission(attempt) is { } rejection)
            {
                return StartRejection(attempt, rejection);
            }

            var key = MaxConcurrentPartitions == 1 ? SerialKey : partition;
            return Enqueue(attempt, key, _phase);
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
            if (_stopped)
            {
                return Task.CompletedTask;
            }

            if (RejectionAtAdmission(attempt) is { } rejection)
            {
                return StartRejection(attempt, rejection);
            }

            // The barrier owns a phase. Work on either side stays ordered even if the barrier is pruned.
            var completion = Enqueue(attempt, partition: null, ++_phase);
            _phase++;
            return completion;
        }
    }

    /// <summary>
    /// Stops new deliveries and rejections from starting. Use <see cref="Drain"/> to await those already in flight.
    /// </summary>
    public void Stop()
    {
        lock (_lock)
        {
            _stopped = true;
        }
    }

    /// <summary>
    /// Waits for all work that is scheduled or running to finish. Failures are not rethrown: draining never throws.
    /// </summary>
    /// <returns>A task that completes when everything scheduled so far has finished.</returns>
    public async Task Drain()
    {
        Task[] pending;
        lock (_lock)
        {
            pending = [.. _deliveries.Select(delivery => delivery.Completion.Task), .. _rejections];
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

        if (_pending.Count >= _maxPendingDeliveries)
        {
            PruneStaleDeliveries();
            if (_pending.Count >= _maxPendingDeliveries)
            {
                return DeliveryRejection.QueueFull;
            }
        }

        return IsStale(attempt) ? DeliveryRejection.Stale : null;
    }

    void PruneStaleDeliveries()
    {
        _pending.RemoveWhere(node =>
        {
            var delivery = node.Value;
            if (delivery.QueuedAttempt is not { } attempt || !IsStale(attempt))
            {
                return false;
            }

            delivery.QueuedAttempt = null;
            Unlink(node);
            delivery.SlotWait?.Cancel();
            StartRejection(attempt, DeliveryRejection.Stale, delivery.Completion);
            return true;
        });
        DispatchReadyDeliveries();
    }

    bool IsStale(DeliveryAttempt attempt) =>
        attempt.Reject is not null && attempt.StaleAt is { } staleAt && staleAt <= _timeProvider.GetUtcNow();

    Task Enqueue(DeliveryAttempt attempt, string? partition, long phase)
    {
        var delivery = new ScheduledDelivery(attempt, partition, phase);
        var node = _deliveries.AddLast(delivery);
        if (attempt.Reject is not null)
        {
            _pending.Add(node);
        }

        if (_deliveries.First!.Value.Phase == delivery.Phase)
        {
            Dispatch(node);
        }

        return delivery.Completion.Task;
    }

    void DispatchReadyDeliveries()
    {
        // Only the earliest live phase can run. A pruned barrier needs no placeholder: its predecessors
        // and successors retain distinct phases for as long as they need to wait for each other.
        var head = _deliveries.First;
        for (var node = head; node is not null && node.Value.Phase == head!.Value.Phase; node = node.Next)
        {
            Dispatch(node);
        }
    }

    void Dispatch(LinkedListNode<ScheduledDelivery> node)
    {
        var delivery = node.Value;
        var canDispatch = delivery.Partition is { } partition
            ? _activePartitions.Add(partition)
            : !delivery.IsDispatched;
        if (!canDispatch)
        {
            return;
        }

        delivery.IsDispatched = true;
        _ = StartDetached(() => RunAndAdvance(node));
    }

    void Unlink(LinkedListNode<ScheduledDelivery> node)
    {
        _deliveries.Remove(node);
        if (node.Value.IsDispatched && node.Value.Partition is { } partition)
        {
            _activePartitions.Remove(partition);
        }
    }

    Task StartRejection(DeliveryAttempt attempt, DeliveryRejection rejection, TaskCompletionSource? completion = null)
    {
        var task = StartDetached(() => Reject(attempt, rejection));
        _rejections.Add(task);
        _ = task.ContinueWith(
            completed =>
            {
                lock (_lock)
                {
                    _rejections.Remove(completed);
                    completion?.TrySetFromTask(completed);
                }
            },
            CancellationToken.None,
            TaskContinuationOptions.ExecuteSynchronously,
            TaskScheduler.Default);
        return task;
    }

    async Task Reject(DeliveryAttempt attempt, DeliveryRejection rejection)
    {
        try
        {
            Task response;
            lock (_lock)
            {
                // Start the response before Stop can let the caller dispose the stream. Await it outside the lock.
                if (_stopped)
                {
                    return;
                }

                response = attempt.Reject!(rejection);
            }

            await response;
        }
        catch
        {
            Stop();
            throw;
        }
    }

    async Task RunAndAdvance(LinkedListNode<ScheduledDelivery> node)
    {
        var work = Run(node.Value, node.Value.Partition is not null);
        await work.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        lock (_lock)
        {
            if (node.List is null)
            {
                // Pruning already unlinked this slot waiter and handed completion to its rejection.
                return;
            }

            Unlink(node);
            _pending.Remove(node);
            node.Value.Completion.TrySetFromTask(work);
            DispatchReadyDeliveries();
        }
    }

    async Task Run(ScheduledDelivery delivery, bool useSlot)
    {
        var hasSlot = false;
        try
        {
            var work = TakeReadyWork(delivery, useSlot);
            if (work is null)
            {
                hasSlot = await TryAcquireSlot(delivery);
                if (!hasSlot)
                {
                    return;
                }

                work = TakeReadyWork(delivery, needsSlot: false)!;
            }

            await work();
        }
        catch
        {
            Stop();
            throw;
        }
        finally
        {
            if (hasSlot)
            {
                ReleaseSlot();
            }
        }
    }

    async Task<bool> TryAcquireSlot(ScheduledDelivery delivery)
    {
        try
        {
            return await AcquireSlot(delivery);
        }
        catch (ObjectDisposedException)
        {
            // A pruned delivery can still be finishing after the scheduler drained and disposed; it has nothing to run.
            return false;
        }
    }

    async Task<bool> AcquireSlot(ScheduledDelivery delivery)
    {
        if (_slots.Wait(0))
        {
            return true;
        }

        using var wait = new CancellationTokenSource();
        lock (_lock)
        {
            if (_stopped || delivery.QueuedAttempt is null)
            {
                return false;
            }

            delivery.SlotWait = wait;
        }

        try
        {
            await _slots.WaitAsync(wait.Token);
            return true;
        }
        catch (OperationCanceledException) when (wait.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            lock (_lock)
            {
                delivery.SlotWait = null;
            }
        }
    }

    Func<Task>? TakeReadyWork(ScheduledDelivery delivery, bool needsSlot)
    {
        lock (_lock)
        {
            if (_stopped || delivery.QueuedAttempt is not { } attempt)
            {
                return static () => Task.CompletedTask;
            }

            if (IsStale(attempt))
            {
                delivery.QueuedAttempt = null;
                return () => Reject(attempt, DeliveryRejection.Stale);
            }

            if (needsSlot)
            {
                return null;
            }

            delivery.QueuedAttempt = null;
            return attempt.Work;
        }
    }

    void ReleaseSlot()
    {
        try
        {
            _slots.Release();
        }
        catch (ObjectDisposedException)
        {
            // Disposed after stopping while this work was still finishing; there is nobody left to wait for the slot.
        }
    }

    sealed class ScheduledDelivery(DeliveryAttempt attempt, string? partition, long phase)
    {
        public string? Partition { get; } = partition;

        public long Phase { get; } = phase;

        public TaskCompletionSource Completion { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public bool IsDispatched { get; set; }

        public DeliveryAttempt? QueuedAttempt { get; set; } = attempt;

        public CancellationTokenSource? SlotWait { get; set; }
    }
}
