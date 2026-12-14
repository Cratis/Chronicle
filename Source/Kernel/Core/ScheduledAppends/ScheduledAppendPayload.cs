// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.ScheduledAppends;

/// <summary>
/// What is stored for a scheduled append beyond what delivery filters by: the event and how it is appended.
/// </summary>
/// <param name="Event">The event to append.</param>
/// <param name="Causation">The causation chain of the request that scheduled it.</param>
/// <param name="CausedBy">The identity that scheduled it, which the event is appended as.</param>
/// <param name="CorrelationId">The correlation of the request that scheduled it.</param>
public record ScheduledAppendPayload(EventToAppend Event, IEnumerable<Causation> Causation, Identity CausedBy, CorrelationId CorrelationId);
