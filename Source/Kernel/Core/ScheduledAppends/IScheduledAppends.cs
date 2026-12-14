// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;
using Orleans.CodeGeneration;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Defines the grain that stores and delivers the scheduled appends of one namespace: events appended when they are due.
/// </summary>
[Version(1)]
public interface IScheduledAppends : IGrainWithStringKey
{
    /// <summary>
    /// Schedules an append, replacing a pending schedule of the same key.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence the event is appended to.</param>
    /// <param name="key">The caller's key, unique in the event sequence.</param>
    /// <param name="due">When the event is appended.</param>
    /// <param name="event">The event to append.</param>
    /// <param name="causation">The causation chain of the request.</param>
    /// <param name="causedBy">The identity scheduling the append, which the event is appended as.</param>
    /// <param name="correlationId">The correlation of the request.</param>
    /// <returns>The outcome.</returns>
    Task<ScheduleAppendResult> Schedule(
        string eventSequenceId,
        string key,
        DateTimeOffset due,
        EventToAppend @event,
        IEnumerable<Causation> causation,
        Identity causedBy,
        CorrelationId correlationId);

    /// <summary>
    /// Cancels a pending schedule.
    /// </summary>
    /// <param name="eventSequenceId">The event sequence.</param>
    /// <param name="key">The key.</param>
    /// <returns>The outcome.</returns>
    Task<CancelScheduledAppendResult> Cancel(string eventSequenceId, string key);

    /// <summary>
    /// Delivers what is due and arms the timer for what is next.
    /// </summary>
    /// <returns>Awaitable task.</returns>
    Task Wake();
}
