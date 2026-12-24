// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Sinks;

/// <summary>
/// The position of the last event a read model instance has handled, as far as its sink can tell.
/// </summary>
public record LastHandledPosition
{
    /// <summary>Gets the result for a sink that cannot tell. It says nothing about whether there is an instance.</summary>
    public static readonly LastHandledPosition Unknown = new(LastHandledPositionOutcome.Unknown, EventSequenceNumber.Unavailable);

    /// <summary>Gets the result for a key without an instance.</summary>
    public static readonly LastHandledPosition NoRow = new(LastHandledPositionOutcome.NoRow, EventSequenceNumber.Unavailable);

    LastHandledPosition(LastHandledPositionOutcome outcome, EventSequenceNumber sequenceNumber)
    {
        Outcome = outcome;
        SequenceNumber = sequenceNumber;
    }

    /// <summary>Gets the outcome, which tells the three results apart.</summary>
    public LastHandledPositionOutcome Outcome { get; }

    /// <summary>
    /// Gets the position. It is <see cref="EventSequenceNumber.Unavailable"/> unless the outcome is <see cref="LastHandledPositionOutcome.Position"/>.
    /// </summary>
    public EventSequenceNumber SequenceNumber { get; }

    /// <summary>
    /// Creates the result for an instance holding a position.
    /// </summary>
    /// <param name="sequenceNumber">The position of the last event the instance has handled.</param>
    /// <returns>The result.</returns>
    public static LastHandledPosition At(EventSequenceNumber sequenceNumber) => new(LastHandledPositionOutcome.Position, sequenceNumber);
}
