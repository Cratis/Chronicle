// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Projections;

/// <summary>
/// Represents a parked <see cref="ProjectionFuture"/> identified by the event type that produced it, used for de-duplication.
/// </summary>
/// <param name="Id">The identifier of the parked future.</param>
/// <param name="EventType">The type of the event the future was created from.</param>
public record ParkedFutureReference(ProjectionFutureId Id, EventType EventType);
