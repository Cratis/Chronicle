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
    /// An id that reaches this age without refusals or session loss clears the reset history.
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
    bool _reportedError;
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
    /// Records the start of the new id after the disconnect callbacks finish.
    /// </summary>
    internal void ObserveConnectionId()
    {
        lock (_gate)
        {
            ObserveConnectionId(_timeProvider.GetTimestamp());
        }
    }

    /// <summary>
    /// Reports a refused registration, which can still recover on the same connection id.
    /// </summary>
    /// <param name="connectionId">The connection id used to open the refused stream.</param>
    internal void ReportRefusal(ConnectionId connectionId)
    {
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
                _logger.LastingConnectionRefusal(connectionId, _refusalReports);
            }

            if (_resetOnLastingRefusal)
            {
                RequestReset(connectionId, "lasting connection refusal", now);
            }
        }
    }

    /// <summary>
    /// Reports that retrying the stream on the same connection id cannot succeed.
    /// </summary>
    /// <param name="connectionId">The connection id used to open the failed stream.</param>
    internal void ReportSessionLost(ConnectionId connectionId)
    {
        lock (_gate)
        {
            var now = _timeProvider.GetTimestamp();
            if (TryAcceptReport(connectionId, now))
            {
                RequestReset(connectionId, "ClientIsNotConnected", now);
            }
        }
    }

    void ObserveConnectionId(long now)
    {
        var liveId = _getCurrentId();
        if (liveId != _currentId)
        {
            _currentId = liveId;
            _idStartedAt = now;
            _reportedError = false;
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

        if (!_reportedError && _timeProvider.GetElapsedTime(_idStartedAt, now) >= HealthyDuration)
        {
            _lastResetAt = null;
            _nextInterval = _initialInterval;
        }

        _reportedError = true;
        return true;
    }

    void RequestReset(ConnectionId connectionId, string reason, long now)
    {
        // The watchdog consumes its flag before running disconnect handlers, which still see the old id.
        _resetPending = true;
        var remaining = TimeUntilReset(now);
        if (remaining <= TimeSpan.Zero)
        {
            SignalReconnect(connectionId, reason, now);
            return;
        }

        _logger.SessionResetHeldBack(connectionId, reason, remaining);
        _scheduledReason = reason;
        if (!_resetTimerRunning)
        {
            _resetTimerRunning = true;
            _ = ExecutionContextDetached.Start(() => _tasks.Run(ResetWhenDue, _shutdown));
        }
    }

    TimeSpan TimeUntilReset(long now) => _lastResetAt is long lastResetAt
        ? _pacingInterval - _timeProvider.GetElapsedTime(lastResetAt, now)
        : TimeSpan.Zero;

    async Task ResetWhenDue()
    {
        try
        {
            while (true)
            {
                TimeSpan remaining;
                lock (_gate)
                {
                    var now = _timeProvider.GetTimestamp();
                    ObserveConnectionId(now);
                    if (_shutdown.IsCancellationRequested || _scheduledReason is not { } reason)
                    {
                        _resetTimerRunning = false;
                        return;
                    }

                    remaining = TimeUntilReset(now);
                    if (remaining <= TimeSpan.Zero)
                    {
                        _scheduledReason = null;
                        _resetTimerRunning = false;
                        SignalReconnect(_currentId, reason, now);
                        return;
                    }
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
    }

    void SignalReconnect(ConnectionId connectionId, string reason, long now)
    {
        ObserveConnectionId(now);
        if (_shutdown.IsCancellationRequested || connectionId != _currentId)
        {
            return;
        }

        var repeating = _lastResetAt.HasValue;
        _lastResetAt = now;
        var jitter = 0.5 + (0.5 * Math.Clamp(_nextJitter(), 0, 1));
        _pacingInterval = jitter == 1 ? _nextInterval : _nextInterval * jitter;
        _nextInterval = _nextInterval.Ticks > _maximumInterval.Ticks / 2 ? _maximumInterval : _nextInterval * 2;
        _requestReconnect();
        _logger.SessionResetRequested(repeating ? LogLevel.Error : LogLevel.Warning, connectionId, reason, _pacingInterval);
    }
}
