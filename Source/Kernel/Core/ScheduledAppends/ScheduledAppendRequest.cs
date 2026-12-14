// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// Represents a schedule an append carries, committed with the append's events.
/// </summary>
/// <param name="Key">The caller's key, unique in the event sequence; a pending schedule of the same key is replaced.</param>
/// <param name="Due">When the event is appended.</param>
/// <param name="Event">The event to append.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.ScheduledAppends.ScheduledAppendRequest")]
public record ScheduledAppendRequest(
    [property: Id(0)] string Key,
    [property: Id(1)] DateTimeOffset Due,
    [property: Id(2)] EventToAppend Event);
