// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.ObjectModel;
using Cratis.Chronicle.ReadModels;

namespace Cratis.Chronicle.EventSequences;

/// <summary>
/// Represents an ordered collection of events to append together with the decision reads that guard the append.
/// </summary>
/// <remarks>
/// Return this from a reactor handler method when the decision to append was made on read-model state obtained through
/// <see cref="IDecisionReads"/>. Chronicle appends the events guarded by those reads exactly as
/// <see cref="DecisionReadExtensions.AppendMany(IEventSequence, IEnumerable{EventForEventSourceId}, IEnumerable{IDecisionRead})"/>
/// does. When a competing append changed what a read decided on, the handler fails and the observer redelivers it,
/// so the reactor can read again and suppress the duplicate.
/// </remarks>
public sealed class EventsWithDecisionReads
{
    /// <summary>
    /// Initializes a new instance of the <see cref="EventsWithDecisionReads"/> class.
    /// </summary>
    /// <param name="events">The events to append, in append order.</param>
    /// <param name="guardedBy">The decision reads that guard the append.</param>
    /// <exception cref="ArgumentException">Thrown when no decision read is given.</exception>
    public EventsWithDecisionReads(IEnumerable<EventForEventSourceId> events, IEnumerable<IDecisionRead> guardedBy)
    {
        Events = Array.AsReadOnly(events.ToArray());
        var reads = guardedBy.ToArray();
        if (reads.Length == 0)
        {
            throw new ArgumentException("At least one decision read is required.", nameof(guardedBy));
        }

        GuardedBy = Array.AsReadOnly(reads);
    }

    /// <summary>
    /// Gets the events to append, in append order.
    /// </summary>
    public ReadOnlyCollection<EventForEventSourceId> Events { get; }

    /// <summary>
    /// Gets the decision reads that guard the append.
    /// </summary>
    public ReadOnlyCollection<IDecisionRead> GuardedBy { get; }
}
