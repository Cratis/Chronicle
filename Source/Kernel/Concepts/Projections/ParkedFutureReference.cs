// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents a parked <see cref="ProjectionFuture"/> identified by the event type that produced it, used for de-duplication.
/// </summary>
/// <param name="Id">The identifier of the parked future.</param>
/// <param name="EventType">The type of the event the future was created from.</param>
/// <param name="EventSequenceId">The event sequence the event was read from, or null when it is not stored.</param>
/// <param name="IsReference">Whether the future is stored as a reference to its event.</param>
/// <param name="EventSourceId">The event source of the event, or null when it was removed together with the content.</param>
/// <param name="IsStripped">Whether everything that can identify a person was removed from the future.</param>
public record ParkedFutureReference(
    ProjectionFutureId Id,
    EventType EventType,
    EventSequenceId? EventSequenceId = null,
    bool IsReference = false,
    EventSourceId? EventSourceId = null,
    bool IsStripped = false);
