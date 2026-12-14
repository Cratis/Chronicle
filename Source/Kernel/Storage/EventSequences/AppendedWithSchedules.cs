// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.Storage.EventSequences;

/// <summary>
/// Represents events and scheduled appends that were committed together.
/// </summary>
/// <param name="Events">The appended events.</param>
/// <param name="Schedules">What happened to each schedule, in the order they were given.</param>
public record AppendedWithSchedules(IEnumerable<AppendedEvent> Events, IReadOnlyList<ScheduleResult> Schedules);
