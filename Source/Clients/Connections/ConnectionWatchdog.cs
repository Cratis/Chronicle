// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Tasks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Watches the keep-alive heartbeat of a Chronicle connection and drives reconnection when the
/// session drops, retrying with capped exponential backoff when a reconnect attempt itself fails.
/// </summary>
/// <remarks>
/// A reconnect attempt can fail before a fresh channel is even dialed - address resolution,
/// load-balancer selection, or channel creation can throw, typically under the very network
/// conditions that dropped the session in the first place. Such a failure must never end
/// reconnection permanently; the watchdog keeps retrying until an attempt completes or the
/// client shuts down.
/// </remarks>
/// <param name="tasks"><see cref="ITaskFactory"/> to run the monitor and delays with.</param>
/// <param name="sessionDropped">Callback invoked when the keep-alive goes stale, before reconnecting.</param>
/// <param name="reconnect">Callback performing a full reconnect - resolving addresses, dialing a fresh channel and re-establishing the session.</param>
/// <param name="logger"><see cref="ILogger{TCategoryName}"/> for diagnostics.</param>
/// <param name="cancellationToken">The client's <see cref="CancellationToken"/> - cancelling it stops the watchdog.</param>
/// <param name="timeProvider">Optional <see cref="TimeProvider"/> for staleness decisions. Defaults to the system clock.</param>
public class ConnectionWatchdog(
    ITaskFactory tasks,
    Func<Task> sessionDropped,
    Func<Task> reconnect,
    ILogger<ConnectionWatchdog> logger,
    CancellationToken cancellationToken,
    TimeProvider? timeProvider = null)
{
    const int MonitorIntervalMilliseconds = 1000;
    const int MaxInitialReconnectDelayMilliseconds = 1000;

    static readonly TimeSpan _keepAliveStaleAfter = TimeSpan.FromSeconds(5);
    static readonly TimeSpan _maxReconnectBackoff = TimeSpan.FromSeconds(30);

    /// <summary>A session that stays up this long was healthy, and the next drop starts over; one that drops sooner is flapping.</summary>
    static readonly TimeSpan _flapWindow = _maxReconnectBackoff;

    readonly TimeProvider _timeProvider = timeProvider ?? TimeProvider.System;
    DateTimeOffset _lastKeepAlive = (timeProvider ?? TimeProvider.System).GetUtcNow();
    int _running;
    int _reconnectRequested;
    DateTimeOffset? _lastReconnectedAt;
    int _quickDrops;

    /// <summary>
    /// Gets or sets what describes the connect attempt for the log when a reconnect attempt fails: the endpoint and phase it reached.
    /// </summary>
    /// <remarks>
    /// Diagnostics only. It must return a description that is safe to log - never a credential or a raw connection string.
    /// </remarks>
    internal Func<string> DiagnosticContext { get; set; } = static () => "no connect context available";

    /// <summary>
    /// Gets a callback that consumes a pending keep-alive stream end for the current attempt.
    /// </summary>
    internal Func<bool> TryConsumeKeepAliveEnd { get; init; } = static () => false;

    /// <summary>
    /// Gets or sets the source of jitter values for reconnect delays. Defaults to values in [0, 1).
    /// </summary>
    internal Func<double> Jitter { get; set; } = Random.Shared.NextDouble;

    /// <summary>
    /// Records that a keep-alive was observed, marking the session as healthy.
    /// </summary>
    public void NotifyKeepAlive() => _lastKeepAlive = _timeProvider.GetUtcNow();

    /// <summary>
    /// Make the watchdog drop the session and reconnect on its next check, even though keep-alives still arrive.
    /// </summary>
    public void RequestReconnect() => Interlocked.Exchange(ref _reconnectRequested, 1);

    /// <summary>
    /// Starts monitoring the keep-alive heartbeat. Idempotent - a monitor that is already
    /// running is left alone.
    /// </summary>
    public void Start()
    {
        if (Interlocked.Exchange(ref _running, 1) == 1)
        {
            return;
        }

        _ = ExecutionContextDetached.Start(() => tasks.Run(RunAsync, cancellationToken));
    }

    /// <summary>
    /// The wait before the first reconnect attempt of a drop.
    /// </summary>
    /// <remarks>
    /// A session that comes up and drops again straight away - a kernel answering ClientIsNotConnected right after the
    /// registration, say - would otherwise be reconnected within a second, for ever. Each drop within the flap window of the
    /// last reconnect doubles the wait, up to the longest reconnect backoff, and a session that stayed up for the whole window
    /// starts over with the short jittered wait.
    /// </remarks>
    int InitialDelay()
    {
        var flapping = _lastReconnectedAt is { } at && _timeProvider.GetUtcNow() - at < _flapWindow;
        _quickDrops = flapping ? _quickDrops + 1 : 0;
        return _quickDrops == 0
            ? (int)(Math.Clamp(Jitter(), 0, 1) * MaxInitialReconnectDelayMilliseconds)
            : (int)BackoffFor(_quickDrops + 1).TotalMilliseconds;
    }

    TimeSpan BackoffFor(int attempt)
    {
        var ceiling = Math.Min(_maxReconnectBackoff.TotalSeconds, Math.Pow(2, attempt - 1));
        var jitter = Math.Clamp(Jitter(), 0, 1);
        return TimeSpan.FromSeconds(ceiling * (0.5 + (0.5 * jitter)));
    }

    string DescribeAttempt()
    {
        try
        {
            return DiagnosticContext();
        }
        catch (Exception)
        {
            return "no connect context available";
        }
    }

    async Task RunAsync()
    {
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                await tasks.Delay(MonitorIntervalMilliseconds, cancellationToken);
                var requested = Interlocked.Exchange(ref _reconnectRequested, 0) == 1;
                var streamEnded = TryConsumeKeepAliveEnd();
                if (!requested && !streamEnded && _timeProvider.GetUtcNow() - _lastKeepAlive <= _keepAliveStaleAfter)
                {
                    continue;
                }

                await NotifySessionDropped();
                await ReconnectWithRetry();
            }
        }
        catch (Exception ex) when (ex is ObjectDisposedException || (ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
        {
            // Expected on shutdown or disposal - let the monitor exit.
        }
        finally
        {
            Interlocked.Exchange(ref _running, 0);
        }
    }

    async Task NotifySessionDropped()
    {
        try
        {
            await sessionDropped();
        }
        catch (Exception ex) when (ex is not ObjectDisposedException && (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested))
        {
            // A failing drop notification must not prevent the reconnect that follows.
            logger.SessionDroppedNotificationFailed(ex);
        }
    }

    async Task ReconnectWithRetry()
    {
        await tasks.Delay(InitialDelay(), cancellationToken);

        for (var attempt = 1; !cancellationToken.IsCancellationRequested; attempt++)
        {
            logger.Reconnecting(attempt);
            try
            {
                await reconnect();
                _lastReconnectedAt = _timeProvider.GetUtcNow();
                return;
            }
            catch (Exception ex) when (ex is ObjectDisposedException || (ex is OperationCanceledException && cancellationToken.IsCancellationRequested))
            {
                throw;
            }
            catch (Exception ex)
            {
                var backoff = BackoffFor(attempt);
                logger.ReconnectAttemptFailed(attempt, backoff.TotalSeconds, DescribeAttempt(), ex);
                await tasks.Delay((int)backoff.TotalMilliseconds, cancellationToken);
            }
        }
    }
}
