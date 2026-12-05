// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using Cratis.Chronicle.Connections;

namespace Cratis.Chronicle.Observation;

/// <summary>Admits observation starts on one connection in queue order.</summary>
internal sealed class ObserverStartPacer
{
    static readonly ConditionalWeakTable<IChronicleConnection, ObserverStartPacer> _pacers = new();

    readonly Lock _sync = new();
    readonly LinkedList<Waiter> _waiters = new();
    readonly int _capacity;
    readonly TimeSpan _settle;
    readonly TimeSpan _jitterLimit;
    readonly TimeProvider _timeProvider;
    readonly Func<double> _jitter;
    int _active;
    bool _admitting;

    /// <summary>Initializes a pacer using a clock and a source of jitter.</summary>
    /// <param name="options">The start window settings.</param>
    /// <param name="timeProvider">The clock for settle and jitter delays.</param>
    /// <param name="jitter">Returns a value in [0, 1] scaling the maximum jitter.</param>
    internal ObserverStartPacer(ObserverStartPacingOptions options, TimeProvider timeProvider, Func<double> jitter)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(options.MaxConcurrentStarts, nameof(options.MaxConcurrentStarts));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.StartSettleTime, TimeSpan.Zero, nameof(options.StartSettleTime));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaxStartJitter, TimeSpan.Zero, nameof(options.MaxStartJitter));
        _capacity = options.MaxConcurrentStarts;
        _settle = options.StartSettleTime;
        _jitterLimit = options.MaxStartJitter;
        _timeProvider = timeProvider;
        _jitter = jitter;
    }

    bool CanAdmit => !_admitting && _active < _capacity;

    /// <summary>Gets the shared pacer for the connection.</summary>
    /// <param name="connection">The connection that carries the streams.</param>
    /// <param name="options">The start window settings.</param>
    /// <returns>The pacer shared across event stores on the connection.</returns>
    internal static ObserverStartPacer For(IChronicleConnection connection, ObserverStartPacingOptions options) =>
        For(connection, options, TimeProvider.System, Random.Shared.NextDouble);

    /// <summary>Gets the shared pacer, using the supplied clock and jitter source if it must be created.</summary>
    /// <param name="connection">The connection that carries the streams.</param>
    /// <param name="options">The start window settings.</param>
    /// <param name="timeProvider">The clock for settle and jitter delays.</param>
    /// <param name="jitter">Returns a value in [0, 1] scaling the maximum jitter.</param>
    /// <returns>The pacer shared across event stores on the connection.</returns>
    internal static ObserverStartPacer For(IChronicleConnection connection, ObserverStartPacingOptions options, TimeProvider timeProvider, Func<double> jitter) =>
        _pacers.GetValue(connection, _ => new(options, timeProvider, jitter));

    /// <summary>Waits for a start window, without starting its settle timer.</summary>
    /// <param name="cancellationToken">Cancels the wait and returns any acquired window.</param>
    /// <returns>A lease held until the stream opens and settles, delivers, ends, or is cancelled.</returns>
    internal Task<ObserverStartLease> Acquire(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (_capacity == 0)
        {
            return Task.FromResult(ObserverStartLease.Disabled);
        }

        LinkedListNode<Waiter> waiter;
        lock (_sync)
        {
            if (CanAdmit && _waiters.Count == 0)
            {
                return Task.FromResult(AcquireImmediately(cancellationToken));
            }

            waiter = _waiters.AddLast(new Waiter());
        }

        _ = WaitForTurn(waiter, cancellationToken);
        return waiter.Value.Lease.Task;
    }

    ObserverStartLease AcquireImmediately(CancellationToken cancellationToken)
    {
        _active++;
        try
        {
            return CreateLease(cancellationToken);
        }
        catch
        {
            _active--;
            throw;
        }
    }

    async Task WaitForTurn(LinkedListNode<Waiter> node, CancellationToken cancellationToken)
    {
        var waiter = node.Value;
        await using var cancellation = cancellationToken.Register(() => CancelWaiter(node));
        if (!await waiter.Turn.Task.ConfigureAwait(false))
        {
            waiter.Lease.SetCanceled(cancellationToken);
            return;
        }

        ObserverStartLease? lease = null;
        Exception? error = null;
        try
        {
            await WaitForJitter(cancellationToken).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            lease = CreateLease(cancellationToken);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        CompleteTurn(waiter, lease, error, cancellationToken);
    }

    void CompleteTurn(Waiter waiter, ObserverStartLease? lease, Exception? error, CancellationToken cancellationToken)
    {
        lock (_sync)
        {
            if (lease is not null)
            {
                waiter.Lease.SetResult(lease);
            }
            else
            {
                _active--;
                if (error is OperationCanceledException && cancellationToken.IsCancellationRequested)
                {
                    waiter.Lease.SetCanceled(cancellationToken);
                }
                else
                {
                    waiter.Lease.SetException(error!);
                }
            }

            _admitting = false;
            AdmitNext();
        }
    }

    async Task WaitForJitter(CancellationToken cancellationToken)
    {
        var delay = _jitterLimit * Math.Clamp(_jitter(), 0, 1);
        while (delay > TimeSpan.Zero)
        {
            var slice = delay <= ObserverStartLease.MaxTimerDelay ? delay : ObserverStartLease.MaxTimerDelay;
            await Task.Delay(slice, _timeProvider, cancellationToken).ConfigureAwait(false);
            delay -= slice;
        }
    }

    ObserverStartLease CreateLease(CancellationToken cancellationToken) => new(ReturnPermit, _timeProvider, _settle, cancellationToken);

    void CancelWaiter(LinkedListNode<Waiter> waiter)
    {
        lock (_sync)
        {
            if (waiter.List is not null)
            {
                _waiters.Remove(waiter);
                waiter.Value.Turn.SetResult(false);
            }
        }
    }

    void ReturnPermit()
    {
        lock (_sync)
        {
            _active--;
            AdmitNext();
        }
    }

    /// <summary>
    /// Serializes the jitter of queued admissions so a later waiter cannot bypass the current one.
    /// </summary>
    void AdmitNext()
    {
        if (CanAdmit && _waiters.First is { } next)
        {
            _waiters.RemoveFirst();
            _admitting = true;
            _active++;
            next.Value.Turn.SetResult(true);
        }
    }

    sealed class Waiter
    {
        public TaskCompletionSource<bool> Turn { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

        public TaskCompletionSource<ObserverStartLease> Lease { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    }
}
