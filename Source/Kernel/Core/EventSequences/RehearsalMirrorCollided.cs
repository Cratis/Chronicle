// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// The exception that is thrown when copies of production's events could not take their positions in a rehearsal's event
/// log, because something else wrote there. The event log grain is its only writer, so this means a second writer exists.
/// </summary>
/// <param name="namespace">The <see cref="EventStoreNamespaceName"/> of the rehearsal.</param>
/// <param name="nextAvailable">The next sequence number storage reported as free.</param>
public class RehearsalMirrorCollided(EventStoreNamespaceName @namespace, EventSequenceNumber nextAvailable)
    : Exception($"Copies of production's events could not be written to the event log of rehearsal namespace '{@namespace}': the position was taken; the next free position is {nextAvailable}");
