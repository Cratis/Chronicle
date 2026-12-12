// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Benchmarks.Storage.ShapeLoad;

/// <summary>Maps generated events to the real storage append contract.</summary>
internal static class ShapeEventMapping
{
    /// <summary>Converts one event using the catalog schema for its generation.</summary>
    /// <param name="event">The generated event.</param>
    /// <param name="schema">The matching catalog schema.</param>
    /// <param name="converter">The Chronicle content converter.</param>
    /// <returns>The storage event.</returns>
    public static EventToAppendToStorage ToAppend(ShapeEvent @event, JsonSchema schema, IExpandoObjectConverter converter) => new(
        @event.Position,
        new(@event.EventSourceType),
        @event.EventSourceId,
        @event.EventStreamType,
        @event.EventStreamId,
        new(@event.EventTypeId, @event.EventTypeGeneration),
        new(@event.CorrelationId),
        [],
        [],
        @event.Tags.Select(tag => new Tag(tag)),
        @event.Occurred,
        converter.ToExpandoObject(JsonNode.Parse(@event.Content)!.AsObject(), schema),
        EventHash.NotSet,
        @event.Subject is null ? null : new Subject(@event.Subject))
    {
        NamedTags = [.. @event.NamedTags.Select(tag => new NamedTag(tag.Name, tag.Value))]
    };
}
