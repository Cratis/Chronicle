// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Events;

/// <summary>
/// Stops a handler for an earlier generation from being given later content because the kernel withheld the history.
/// </summary>
internal static class WithheldHistory
{
    /// <summary>
    /// Ensures the delivered content can stand in for the generation a handler targets, when that generation is not delivered.
    /// </summary>
    /// <param name="context">The <see cref="EventContext"/> of the delivered content.</param>
    /// <param name="targetGeneration">The <see cref="EventTypeGeneration"/> the handler targets.</param>
    /// <param name="historyWithheld">Whether the kernel withheld the history of the event.</param>
    /// <exception cref="EventGenerationWithheld">The handler targets an earlier generation and the history was withheld.</exception>
    /// <remarks>
    /// The kernel delivers the newest generation it stored, so a later target was never stored and nothing of it was withheld.
    /// </remarks>
    internal static void EnsureGenerationNotWithheld(this EventContext context, EventTypeGeneration targetGeneration, bool historyWithheld)
    {
        if (historyWithheld && targetGeneration.Value < context.EventType.Generation.Value)
        {
            throw new EventGenerationWithheld(context.EventType.Id, targetGeneration, context.SequenceNumber);
        }
    }
}
