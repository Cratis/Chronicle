// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an event to append when it is due, committed together with the events of an
/// <see cref="IEventSequence.AppendManyWithSchedules"/> or not at all.
/// </summary>
/// <param name="Key">The key of the schedule, unique in the event sequence. A pending schedule of the same key is replaced; the same content again changes nothing.</param>
/// <param name="Due">When the event is appended. A time in the past is appended as soon as the kernel delivers it.</param>
/// <param name="Event">The event, routed as any event of an append is. Its idempotency key is not used: the kernel appends it once by the key of the schedule.</param>
public record ScheduledEvent(string Key, DateTimeOffset Due, EventForEventSourceId Event);
