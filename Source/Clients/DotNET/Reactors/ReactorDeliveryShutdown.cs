// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Reactors;

/// <summary>
/// Closes admission and drains the reactor deliveries across all stores belonging to one client.
/// </summary>
internal sealed class ReactorDeliveryShutdown : IDisposable
{
    static readonly TimeSpan _drainTimeout = TimeSpan.FromSeconds(5);

    readonly Lock _gate = new();
    readonly CancellationTokenSource _stopping = new();
    TaskCompletionSource? _drained;
    int _inFlight;

    /// <summary>
    /// Initializes a new instance of the <see cref="ReactorDeliveryShutdown"/> class.
    /// </summary>
    public ReactorDeliveryShutdown() => Stopping = _stopping.Token;

    /// <summary>
    /// Gets the token marking the start of shutdown, before the transport is torn down.
    /// </summary>
    public CancellationToken Stopping { get; }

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
    public void Dispose()
    {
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
            drain.Wait(_drainTimeout);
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
}
