// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The outcome of cancelling a schedule.
/// </summary>
public enum CancelOutcome
{
    /// <summary>
    /// The pending schedule was cancelled.
    /// </summary>
    Cancelled = 0,

    /// <summary>
    /// There is no schedule for the key.
    /// </summary>
    NotFound = 1,

    /// <summary>
    /// The schedule is delivered, being delivered, failed or already cancelled, so it was not cancelled now.
    /// </summary>
    NotPending = 2
}
