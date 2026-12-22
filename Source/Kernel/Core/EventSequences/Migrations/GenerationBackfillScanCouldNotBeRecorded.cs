// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Exception thrown when a generation backfill cannot record its scan state.
/// </summary>
/// <param name="eventTypeId">The event type being backfilled.</param>
/// <param name="innerException">The underlying failure, if available.</param>
public class GenerationBackfillScanCouldNotBeRecorded(EventTypeId eventTypeId, Exception? innerException = null)
    : Exception($"The generation backfill for event type {eventTypeId} could not record whether its scan is closed.", innerException);
