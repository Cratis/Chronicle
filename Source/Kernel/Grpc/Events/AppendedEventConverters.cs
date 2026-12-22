// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Identities;

namespace Cratis.Chronicle.Services.Events;

/// <summary>
/// Converter methods for <see cref="AppendedEvent"/>.
/// </summary>
internal static class AppendedEventConverters
{
    /// <summary>
    /// Convert to contract version of <see cref="AppendedEvent"/>.
    /// </summary>
    /// <param name="event"><see cref="AppendedEvent"/> to convert.</param>
    /// <param name="jsonSerializerOptions">Options for JSON serialization.</param>
    /// <returns>Converted contract version.</returns>
    public static Contracts.Events.AppendedEvent ToContract(this AppendedEvent @event, JsonSerializerOptions jsonSerializerOptions)
    {
        var publicEvent = PublicEventContentRedactor.Redact(@event, jsonSerializerOptions);
        return new()
        {
            Context = publicEvent.Context.ToContract(),
            Content = JsonSerializer.Serialize(publicEvent.Content, jsonSerializerOptions),
            OriginalContent = publicEvent.OriginalContent,
            Revisions = publicEvent.Revisions.Select(c => c.ToContract()).ToList(),
            GenerationalContent = publicEvent.GenerationalContent.ToDictionary(kvp => kvp.Key, kvp => kvp.Value),
            HistoryWithheld = publicEvent.HistoryWithheld
        };
    }

    /// <summary>
    /// Convert a collection of <see cref="AppendedEvent"/> to a collection of <see cref="Contracts.Events.AppendedEvent"/>.
    /// </summary>
    /// <param name="events">Collection of <see cref="AppendedEvent"/> to convert.</param>
    /// <param name="jsonSerializerOptions">Options for JSON serialization.</param>
    /// <returns>Converted collection of <see cref="Contracts.Events.AppendedEvent"/>.</returns>
    public static IList<Contracts.Events.AppendedEvent> ToContract(this IEnumerable<AppendedEvent> events, JsonSerializerOptions jsonSerializerOptions) =>
        events.Select(e => e.ToContract(jsonSerializerOptions)).ToList();

    /// <summary>
    /// Convert to Chronicle version of <see cref="AppendedEvent"/>.
    /// </summary>
    /// <param name="event"><see cref="Contracts.Events.AppendedEvent"/> to convert.</param>
    /// <param name="jsonSerializerOptions">Options for JSON serialization.</param>
    /// <returns>Converted Chronicle version.</returns>
    public static AppendedEvent ToChronicle(this Contracts.Events.AppendedEvent @event, JsonSerializerOptions jsonSerializerOptions) => new(
            @event.Context.ToChronicle(),
            JsonSerializer.Deserialize<ExpandoObject>(@event.Content, jsonSerializerOptions)!)
    {
        HistoryWithheld = @event.HistoryWithheld
    };

    /// <summary>
    /// Convert a <see cref="EventRevision"/> to a <see cref="Contracts.Events.EventRevision"/>.
    /// </summary>
    /// <param name="revision">The revision to convert.</param>
    /// <returns>The converted contract revision.</returns>
    public static Contracts.Events.EventRevision ToContract(this EventRevision revision) => new()
    {
        Generation = revision.EventTypeGeneration,
        CorrelationId = revision.CorrelationId.ToString(),
        CausedBy = revision.CausedBy.ToContract(),
        Occurred = revision.Occurred,
        Content = revision.Content
    };
}
