// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions;

/// <summary>
/// Paces subscription readiness checks without extending the caller's wait budget.
/// </summary>
/// <param name="timeProvider">The clock used to measure and schedule retries.</param>
/// <param name="timeout">The caller's wait budget.</param>
internal sealed class EventStoreSubscriptionPolling(TimeProvider timeProvider, TimeSpan timeout)
{
    static readonly TimeSpan _maximumPollInterval = TimeSpan.FromMilliseconds(250);

    readonly long _startedAt = timeProvider.GetTimestamp();
    TimeSpan _pollInterval = TimeSpan.FromMilliseconds(10);

    /// <summary>
    /// Gets a value indicating whether the wait budget has not yet expired.
    /// </summary>
    internal bool HasTimeLeft => timeProvider.GetElapsedTime(_startedAt) < timeout;

    /// <summary>
    /// Waits for the next poll, doubling the interval up to the cap and never scheduling past the deadline.
    /// </summary>
    /// <returns>True when a wait was scheduled; false when the budget was already exhausted.</returns>
    internal async Task<bool> WaitToRetry()
    {
        var elapsed = timeProvider.GetElapsedTime(_startedAt);
        if (elapsed >= timeout)
        {
            return false;
        }

        var remaining = timeout - elapsed;
        await Task.Delay(remaining < _pollInterval ? remaining : _pollInterval, timeProvider);
        _pollInterval = TimeSpan.FromTicks(Math.Min(_pollInterval.Ticks * 2, _maximumPollInterval.Ticks));
        return true;
    }
}
