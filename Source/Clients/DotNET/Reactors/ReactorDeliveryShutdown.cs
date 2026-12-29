// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors;

/// <summary>
/// Closes admission and drains the reactor deliveries across all stores belonging to one client.
/// </summary>
internal sealed class ReactorDeliveryShutdown : IDisposable
{
    static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(5);

    /// <summary>
    /// The time kept free before a kernel deadline, so the connection closes before the kernel gives up on the delivery.
    /// </summary>
    static readonly TimeSpan _deadlineMargin = TimeSpan.FromSeconds(1);

    readonly Lock _gate = new();
    readonly HashSet<OpenDelivery> _openDeliveries = [];
    readonly TimeProvider _timeProvider;
    readonly Action<Task, TimeSpan> _wait;
    readonly CancellationTokenSource _stopping = new();
    TaskCompletionSource? _drained;
    int _inFlight;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReactorDeliveryShutdown"/> class.
    /// </summary>
    public ReactorDeliveryShutdown()
        : this(TimeProvider.System, static (drain, limit) => drain.Wait(limit))
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="ReactorDeliveryShutdown"/> class with a specific clock and wait.
    /// </summary>
    /// <param name="timeProvider">The clock the delivery deadlines are compared with.</param>
    /// <param name="wait">Blocks until the task completes or the time has passed. It must not depend on a free thread pool thread.</param>
    internal ReactorDeliveryShutdown(TimeProvider timeProvider, Action<Task, TimeSpan> wait)
    {
        _timeProvider = timeProvider;
        _wait = wait;
        Stopping = _stopping.Token;
    }

    /// <summary>
    /// Gets the token marking the start of shutdown, before the transport is torn down.
    /// </summary>
    public CancellationToken Stopping { get; }

    /// <summary>
    /// Schedules a received delivery and keeps its kernel deadline until the delivery has ended, also while it is queued.
    /// </summary>
    /// <param name="deadline">When the kernel gives up on the delivery, or null if it did not say.</param>
    /// <param name="schedule">Schedules the delivery. Called before this method returns, to keep the order of arrival.</param>
    /// <param name="isAwaited">Tells whether the kernel still waits for an answer. It does not once the stream of the delivery has ended.</param>
    /// <returns>A task completing when the scheduled delivery has run, was rejected or was skipped.</returns>
    public async Task Track(DateTimeOffset? deadline, Func<Task> schedule, Func<bool> isAwaited)
    {
        if (deadline is not { } answerBy)
        {
            await schedule().ConfigureAwait(false);
            return;
        }

        var delivery = new OpenDelivery(answerBy, isAwaited);
        lock (_gate)
        {
            _openDeliveries.Add(delivery);
        }

        try
        {
            await schedule().ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                _openDeliveries.Remove(delivery);
            }
        }
    }

    /// <summary>
    /// Runs a delivery if shutdown has not started, using a token cancelled by either the registration or the client.
    /// </summary>
    /// <param name="deliver">The delivery to run on the reactor scheduler.</param>
    /// <param name="registrationToken">The token of the reactor registration.</param>
    /// <returns>A task completing when the delivery finishes or is skipped.</returns>
    public async Task Run(Func<CancellationToken, Task> deliver, CancellationToken registrationToken)
    {
        lock (_gate)
        {
            if (Stopping.IsCancellationRequested)
            {
                return;
            }

            _inFlight++;
        }

        try
        {
            using var delivery = CancellationTokenSource.CreateLinkedTokenSource(registrationToken, Stopping);
            await deliver(delivery.Token).ConfigureAwait(false);
        }
        finally
        {
            lock (_gate)
            {
                if (--_inFlight == 0)
                {
                    _drained?.TrySetResult();
                }
            }
        }
    }

    /// <summary>
    /// Stops admission immediately, then waits for active deliveries and cancellation callbacks up to one deadline.
    /// </summary>
    /// <remarks>
    /// No delivery is answered while stopping. If the kernel gives up on one before the connection closes, it records
    /// the partition as failed instead of delivering the events again, so the wait ends before the earliest kernel deadline.
    /// </remarks>
    public void Dispose()
    {
        // Decided before cancelling: a delivery that ends because of the cancellation is not answered either.
        var limit = GetDrainLimit();

        // CancelAsync marks the token synchronously but runs callbacks off the disposing thread.
        var cancellation = _stopping.CancelAsync();
        Task deliveries;
        lock (_gate)
        {
            deliveries = _inFlight == 0
                ? Task.CompletedTask
                : (_drained ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        }

        // Deliveries run detached on the thread pool, so neither this signal nor cancellation
        // callbacks need the disposing caller's synchronization context to complete.
        var drain = Task.WhenAll(cancellation, deliveries);
        try
        {
            _wait(drain, limit);
        }
        finally
        {
            if (drain.IsCompleted)
            {
                _ = drain.Exception;
                _stopping.Dispose();
            }
            else
            {
                // A handler ignored cancellation. Dispose the source only once it is no longer in use.
                _ = drain.ContinueWith(
                    task =>
                    {
                        _ = task.Exception;
                        _stopping.Dispose();
                    },
                    CancellationToken.None,
                    TaskContinuationOptions.ExecuteSynchronously,
                    TaskScheduler.Default);
            }
        }
    }

    TimeSpan GetDrainLimit()
    {
        OpenDelivery[] openDeliveries;
        lock (_gate)
        {
            openDeliveries = [.. _openDeliveries];
        }

        // Asked outside the gate, because the answer comes from behind the lock of a scheduler.
        // The kernel has already given up on a delivery whose deadline has passed.
        var now = _timeProvider.GetUtcNow();
        var limit = _drainTimeout;
        foreach (var delivery in openDeliveries.Where(delivery => delivery.Deadline > now && delivery.IsAwaited()))
        {
            var remaining = delivery.Deadline - now - _deadlineMargin;
            if (remaining < limit)
            {
                limit = remaining;
            }
        }

        return limit > TimeSpan.Zero ? limit : TimeSpan.Zero;
    }

    sealed class OpenDelivery(DateTimeOffset deadline, Func<bool> isAwaited)
    {
        public DateTimeOffset Deadline { get; } = deadline;

        public Func<bool> IsAwaited { get; } = isAwaited;
    }
}
