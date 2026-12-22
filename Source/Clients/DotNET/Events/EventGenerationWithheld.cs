// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events;

/// <summary>
/// The exception that is thrown when a handler targets an earlier generation of an event type whose history was withheld.
/// </summary>
/// <param name="eventTypeId">The <see cref="EventTypeId"/> of the event.</param>
/// <param name="generation">The <see cref="EventTypeGeneration"/> the handler targets.</param>
/// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the event.</param>
public class EventGenerationWithheld(EventTypeId eventTypeId, EventTypeGeneration generation, EventSequenceNumber sequenceNumber)
    : Exception($"Generation '{generation.Value}' of event type '{eventTypeId.Value}' is not available for the event at sequence number '{sequenceNumber.Value}': its history was withheld because of erasure or redaction");
