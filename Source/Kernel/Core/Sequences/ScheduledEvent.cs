// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Represents an append that is scheduled with the events of an <see cref="AppendManyForEventSources"/>, committed with them or not at all.
/// </summary>
/// <param name="Key">The caller's key, unique in the event sequence; a pending schedule of the same key is replaced.</param>
/// <param name="Due">When the event is appended.</param>
/// <param name="Event">The event to append, routed like any event of the append, with its named tags.</param>
public record ScheduledEvent(string Key, DateTimeOffset Due, EventForEventSourceIdWithNamedTags Event);
