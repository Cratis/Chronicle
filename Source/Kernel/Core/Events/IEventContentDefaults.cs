// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Defines the read-time boundary that fills properties an event was stored without from the defaults its generation schema records.
/// </summary>
/// <remarks>
/// A property added to an existing generation with a default is recorded in the stored generation schema, and nothing
/// is written to events that were stored before it. Every reader gets the default from this boundary instead, so the
/// value is decided once, by the kernel. Only an absent property is filled - an explicit null stays null - and a
/// protected property is never filled. The fill recurses into nested objects and array items.
/// </remarks>
public interface IEventContentDefaults
{
    /// <summary>
    /// Fills the absent properties of the event content from the defaults recorded in the schema of its generation.
    /// </summary>
    /// <param name="event">The <see cref="AppendedEvent"/> to fill.</param>
    /// <param name="schema">The <see cref="JsonSchema"/> of the generation the content is in.</param>
    /// <returns>The same instance when there is nothing to fill, otherwise a copy with the defaults filled in.</returns>
    AppendedEvent Fill(AppendedEvent @event, JsonSchema schema);

    /// <summary>
    /// Fills the absent properties of every generational content the event carries, each from the schema of its generation.
    /// </summary>
    /// <param name="event">The <see cref="AppendedEvent"/> to fill.</param>
    /// <param name="eventTypeSchemas">The schemas known for each <see cref="EventType"/>; a generation without one is left as stored.</param>
    /// <returns>The same instance when there is nothing to fill, otherwise a copy with the defaults filled in.</returns>
    AppendedEvent FillGenerations(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas);

    /// <summary>
    /// Fills unprotected defaults in all history payloads used by a stored join.
    /// </summary>
    /// <param name="event">The event carrying the stored history.</param>
    /// <param name="effectiveSchemas">The effective protection schemas for the stored generations.</param>
    /// <returns>The event with filled history and unchanged current content.</returns>
    internal AppendedEvent FillJoinHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> effectiveSchemas) =>
        FillGenerations(@event, effectiveSchemas);
}
