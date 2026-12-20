// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.Migrations;

/// <summary>
/// Exception thrown when outstanding generation backfills cannot be read.
/// </summary>
/// <param name="eventTypeId">The event type being checked for outstanding backfills.</param>
/// <param name="innerException">The job lookup failure.</param>
public class OutstandingGenerationBackfillsCouldNotBeRead(EventTypeId eventTypeId, Exception innerException)
    : Exception($"Outstanding generation backfills for event type {eventTypeId} could not be read, so a duplicate backfill cannot be ruled out.", innerException);
