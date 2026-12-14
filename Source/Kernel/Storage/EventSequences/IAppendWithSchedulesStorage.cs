// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Defines a store that commits events and scheduled appends in one transaction, so both exist or neither does.
/// </summary>
public interface IAppendWithSchedulesStorage
{
    /// <summary>
    /// Appends events and schedules appends, committing them together.
    /// </summary>
    /// <param name="events">The events to append.</param>
    /// <param name="schedules">The scheduled appends, each scheduled as <see cref="IScheduledAppendsStorage.Schedule"/> does: a pending key is replaced, identical content is a no-op.</param>
    /// <returns>The appended events and the outcome of each schedule, or why nothing was committed.</returns>
    /// <remarks>
    /// A schedule whose key is being delivered refuses the whole append with <see cref="SchedulesDelivering"/>, and nothing is committed.
    /// </remarks>
    Task<Result<AppendedWithSchedules, AppendWithSchedulesFailure>> AppendManyWithSchedules(
        IEnumerable<EventToAppendToStorage> events,
        IReadOnlyList<ScheduledAppend> schedules);
}
