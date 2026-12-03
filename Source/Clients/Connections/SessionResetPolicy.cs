// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Tasks;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.Connections;

/// <summary>
/// Decides when observer stream errors warrant asking the watchdog for a new connection id.
/// </summary>
internal sealed class SessionResetPolicy
{
    /// <summary>
    /// The maximum gap when the connection is constructed directly, without the client's observer backoff settings.
    /// </summary>
    internal static readonly TimeSpan DefaultMaximumRefusalGap = TimeSpan.FromMinutes(2);

    /// <summary>
    /// This long without an accepted report on the current id clears the reset history.
    /// </summary>
    internal static readonly TimeSpan HealthyDuration = TimeSpan.FromMinutes(10);

    readonly Lock _gate = new();
    readonly bool _resetOnLastingRefusal;
    readonly TimeSpan _refusalThreshold;
    readonly TimeSpan _initialInterval;
    readonly TimeSpan _maximumInterval;
    readonly TimeSpan _maximumRefusalGap;
    readonly TimeProvider _timeProvider;
    readonly Func<double> _nextJitter;
    readonly ITaskFactory _tasks;
    readonly Func<ConnectionId> _getCurrentId;
    readonly Action _requestReconnect;
    readonly ILogger<ChronicleConnection> _logger;
    readonly CancellationToken _shutdown;
    ConnectionId _currentId;
    long _idStartedAt;
    long? _lastReportAt;
    long _firstRefusalAt;
    long _lastRefusalAt;
    long _refusalReports;
    bool _lastingRefusalLogged;
    bool _resetPending;
    string? _scheduledReason;
    bool _resetTimerRunning;
    long? _lastResetAt;
    TimeSpan _pacingInterval;
    TimeSpan _nextInterval;

    /// <summary>
    /// Initializes a new instance of the <see cref="SessionResetPolicy"/> class.
    /// </summary>
    /// <param name="options">Observer-reported session reset settings.</param>
    /// <param name="maximumRefusalGap">Longest gap between reports that count toward the same lasting refusal.</param>
    /// <param name="timeProvider">Clock for measuring elapsed time and waiting for the pacing window.</param>
    /// <param name="nextJitter">Selects a value between zero and one in the upper half of the pacing interval.</param>
    /// <param name="tasks">Task factory for the paced reset.</param>
    /// <param name="getCurrentId">Gets the connection's live id.</param>
    /// <param name="requestReconnect">Signals the watchdog to reset the connection.</param>
    /// <param name="logger">Logger for reset diagnostics.</param>
    /// <param name="shutdown">Cancelled when the connection is shutting down.</param>
    internal SessionResetPolicy(
        SessionResetOptions options,
        TimeSpan maximumRefusalGap,
        TimeProvider timeProvider,
        Func<double> nextJitter,
        ITaskFactory tasks,
        Func<ConnectionId> getCurrentId,
        Action requestReconnect,
        ILogger<ChronicleConnection> logger,
        CancellationToken shutdown)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(options.InitialInterval, TimeSpan.Zero, nameof(options.InitialInterval));
        ArgumentOutOfRangeException.ThrowIfLessThan(options.MaximumInterval, options.InitialInterval, nameof(options.MaximumInterval));

        _resetOnLastingRefusal = options.ResetOnLastingRefusal;
        _refusalThreshold = options.RefusalThreshold;
        _initialInterval = options.InitialInterval;
        _maximumInterval = options.MaximumInterval;
        _maximumRefusalGap = maximumRefusalGap;
        _timeProvider = timeProvider;
        _nextJitter = nextJitter;
        _tasks = tasks;
        _getCurrentId = getCurrentId;
        _requestReconnect = requestReconnect;
        _logger = logger;
        _shutdown = shutdown;
        _currentId = getCurrentId();
        _idStartedAt = timeProvider.GetTimestamp();
        _nextInterval = _initialInterval;
    }

    /// <summary>
    /// Records the outcome of a watchdog drop after any disconnect callbacks finish.
    /// </summary>
    /// <param name="droppedId">The connection id when the drop began.</param>
    internal void SessionDropped(ConnectionId droppedId)
    {
        lock (_gate)
        {
            ObserveConnectionId(_timeProvider.GetTimestamp());
            if (droppedId == _currentId && _scheduledReason is null)
            {
                // The watchdog consumed the request even if the handshake never completed and the id did not change.
                _resetPending = false;
            }
        }
    }

    /// <summary>
    /// Reports a refused registration, which can still recover on the same connection id.
    /// </summary>
    /// <param name="connectionId">The connection id used to open the refused stream.</param>
    internal void ReportRefusal(ConnectionId connectionId)
    {
        long? lastingReportCount = null;
        Action? logReset = null;
        lock (_gate)
        {
            var now = _timeProvider.GetTimestamp();
            if (!TryAcceptReport(connectionId, now))
            {
                return;
            }

            if (_refusalReports == 0 || _timeProvider.GetElapsedTime(_lastRefusalAt, now) > _maximumRefusalGap)
            {
                _firstRefusalAt = now;
                _refusalReports = 0;
            }

            _lastRefusalAt = now;
            _refusalReports++;
            if (_timeProvider.GetElapsedTime(_firstRefusalAt, now) < _refusalThreshold)
            {
                return;
            }

            if (!_lastingRefusalLogged)
            {
                _lastingRefusalLogged = true;
                lastingReportCount = _refusalReports;
            }

            if (_resetOnLastingRefusal)
            {
                logReset = RequestReset(connectionId, "lasting connection refusal", now);
            }
        }

        if (lastingReportCount is long count)
        {
            _logger.LastingConnectionRefusal(connectionId, count);
        }

        logReset?.Invoke();
    }

    /// <summary>
    /// Reports that retrying the stream on the same connection id cannot succeed.
    /// </summary>
    /// <param name="connectionId">The connection id used to open the failed stream.</param>
    internal void ReportSessionLost(ConnectionId connectionId)
    {
        Action? logReset;
        lock (_gate)
        {
            var now = _timeProvider.GetTimestamp();
            logReset = TryAcceptReport(connectionId, now) ? RequestReset(connectionId, "ClientIsNotConnected", now) : null;
        }

        logReset?.Invoke();
    }

    void ObserveConnectionId(long now)
    {
        var liveId = _getCurrentId();
        if (liveId != _currentId)
        {
            _currentId = liveId;
            _idStartedAt = now;
            _lastReportAt = null;
            _refusalReports = 0;
            _lastingRefusalLogged = false;
            _resetPending = false;
            _scheduledReason = null;
        }
    }

    bool TryAcceptReport(ConnectionId connectionId, long now)
    {
        ObserveConnectionId(now);
        if (_shutdown.IsCancellationRequested || connectionId != _currentId || _resetPending)
        {
            return false;
        }

        if (_timeProvider.GetElapsedTime(_lastReportAt ?? _idStartedAt, now) >= HealthyDuration)
        {
            _lastResetAt = null;
            _nextInterval = _initialInterval;
        }

        _lastReportAt = now;
        return true;
    }

    Action? RequestReset(ConnectionId connectionId, string reason, long now)
    {
        // The watchdog consumes its flag before running disconnect handlers, which still see the old id.
        _resetPending = true;
        var remaining = TimeUntilReset(now);
        if (remaining <= TimeSpan.Zero)
        {
            return SignalReconnect(connectionId, reason, now);
        }

        _scheduledReason = reason;
        if (!_resetTimerRunning)
        {
            _resetTimerRunning = true;
            _ = ExecutionContextDetached.Start(() => _tasks.Run(ResetWhenDue, _shutdown));
        }

        return () => _logger.SessionResetHeldBack(connectionId, reason, remaining);
    }

    TimeSpan TimeUntilReset(long now) => _lastResetAt is long lastResetAt
        ? _pacingInterval - _timeProvider.GetElapsedTime(lastResetAt, now)
        : TimeSpan.Zero;

    async Task ResetWhenDue()
    {
        var releasedTimer = false;
        try
        {
            while (true)
            {
                var (remaining, logReset) = CheckScheduledReset();
                if (remaining == TimeSpan.Zero)
                {
                    releasedTimer = true;
                    logReset?.Invoke();
                    return;
                }

                // One timer per connection: a new id can reuse the wake-up for the same pacing window.
                // Task.Delay has a platform timer limit, so very large configured intervals can wait in chunks.
                await Task.Delay(TimeSpan.FromTicks(Math.Min(remaining.Ticks, SessionResetOptions.DefaultMaximumInterval.Ticks)), _timeProvider, _shutdown);
            }
        }
        catch (OperationCanceledException) when (_shutdown.IsCancellationRequested)
        {
            // The connection shut down before the reset became eligible.
        }
        finally
        {
            if (!releasedTimer)
            {
                ClearFailedTimer();
            }
        }
    }

    (TimeSpan Remaining, Action? LogReset) CheckScheduledReset()
    {
        lock (_gate)
        {
            var now = _timeProvider.GetTimestamp();
            ObserveConnectionId(now);
            var remaining = _scheduledReason is not null && !_shutdown.IsCancellationRequested ? TimeUntilReset(now) : TimeSpan.Zero;
            if (remaining > TimeSpan.Zero)
            {
                return (remaining, null);
            }

            var logReset = _scheduledReason is { } reason ? SignalReconnect(_currentId, reason, now) : null;
            _scheduledReason = null;

            // Release atomically with the decision to stop so a new request can start its timer.
            _resetTimerRunning = false;
            return (TimeSpan.Zero, logReset);
        }
    }

    void ClearFailedTimer()
    {
        lock (_gate)
        {
            _resetTimerRunning = false;
            if (_scheduledReason is not null)
            {
                _scheduledReason = null;
                _resetPending = false;
            }
        }
    }

    Action? SignalReconnect(ConnectionId connectionId, string reason, long now)
    {
        ObserveConnectionId(now);
        if (_shutdown.IsCancellationRequested || connectionId != _currentId)
        {
            return null;
        }

        var level = _lastResetAt.HasValue ? LogLevel.Error : LogLevel.Warning;
        _lastResetAt = now;
        var jitter = 0.5 + (0.5 * Math.Clamp(_nextJitter(), 0, 1));
        var interval = jitter == 1 ? _nextInterval : _nextInterval * jitter;
        _pacingInterval = interval;
        _nextInterval = _nextInterval.Ticks > _maximumInterval.Ticks / 2 ? _maximumInterval : _nextInterval * 2;
        _requestReconnect();
        return () => _logger.SessionResetRequested(level, connectionId, reason, interval);
    }
}
