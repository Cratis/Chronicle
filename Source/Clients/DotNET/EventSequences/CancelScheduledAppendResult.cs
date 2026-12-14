// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The result of cancelling a scheduled append.
/// </summary>
/// <param name="Status">The outcome.</param>
public record CancelScheduledAppendResult(CancelScheduledAppendStatus Status)
{
    /// <summary>
    /// Gets whether the event is guaranteed never to be appended by the schedule: it was cancelled now or earlier.
    /// </summary>
    public bool IsCancelled => Status is CancelScheduledAppendStatus.Cancelled or CancelScheduledAppendStatus.AlreadyCancelled;
}
