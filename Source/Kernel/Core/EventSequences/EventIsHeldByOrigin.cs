// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The exception that is thrown when a rehearsal or branch is asked to redact or revise an event it reads from its origin's event log.
/// </summary>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> of the rehearsal or branch.</param>
/// <param name="sequenceNumber">The <see cref="EventSequenceNumber"/> of the event.</param>
public class EventIsHeldByOrigin(EventStoreNamespaceName @namespace, EventSequenceNumber sequenceNumber)
    : Exception($"The event at sequence number {sequenceNumber} in '{@namespace}' is read from the event log of its origin, so it cannot be redacted or revised there. A redaction or revision in a rehearsal or branch only reaches its own events; one made in its origin reaches it.");
