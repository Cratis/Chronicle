// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Storage.Projections;

/// <summary>
/// Represents what a stored projection future says about whose data it holds, without its payload.
/// </summary>
/// <param name="Subject">The stored <see cref="Concepts.Events.Subject"/>, or null when none was stored.</param>
/// <param name="EventSourceId">The stored <see cref="Concepts.Events.EventSourceId"/>, or null when none was stored.</param>
/// <param name="HasContext">Whether the future was stored with an event context. Without one the subject is unknown, which is not the same as having no subject.</param>
public record StoredFutureSubject(Subject? Subject, EventSourceId? EventSourceId, bool HasContext)
{
    /// <summary>
    /// Creates a <see cref="StoredFutureSubject"/> from what is stored. An empty value and the placeholders of <see cref="EventContext.Empty"/> count as not stored.
    /// </summary>
    /// <param name="context">The stored event context, or null when the future was stored without one.</param>
    /// <param name="eventSourceId">The stored event source identifier.</param>
    /// <returns>A new <see cref="StoredFutureSubject"/>.</returns>
    public static StoredFutureSubject From(EventContext? context, EventSourceId? eventSourceId) => new(
        IsStored(context?.Subject?.Value, EventContext.Empty.Subject.Value) ? context!.Subject : null,
        IsStored(eventSourceId?.Value, EventContext.Empty.EventSourceId.Value) ? eventSourceId : null,
        context is not null);

    static bool IsStored(string? value, string placeholder) => !string.IsNullOrWhiteSpace(value) && value != placeholder;
}
