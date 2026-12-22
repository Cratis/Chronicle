// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventTypes;

/// <summary>
/// Exception thrown when an explicit event type generation backfill cannot be started.
/// </summary>
/// <param name="eventTypeId">The event type the backfill was requested for.</param>
/// <param name="error">The reason the job could not be started.</param>
public class EventTypeGenerationBackfillCouldNotBeStarted(EventTypeId eventTypeId, StartJobError error)
    : Exception($"Generation backfill for event type {eventTypeId} could not be started: {error}.");
