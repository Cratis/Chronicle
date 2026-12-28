// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Events;

/// <summary>
/// Represents an implementation of <see cref="IEventContentDefaults"/>.
/// </summary>
/// <remarks>
/// Sits on every read path. What to fill is worked out once per schema instance and hangs off that instance through a
/// weak table, like <see cref="EventTypes.EventTypeSchemaCache"/>: a generation whose schema records no default costs one
/// table lookup and returns the event it was given. A changed generation is a new schema instance, so its plan is built
/// anew. Filling is idempotent - a filled property is present - so an event that crosses two release steps is filled once
/// and only looked at the second time.
/// </remarks>
/// <param name="typeFormats">The <see cref="ITypeFormats"/> event content is converted with.</param>
public class EventContentDefaults(ITypeFormats typeFormats) : IEventContentDefaults
{
    readonly ConditionalWeakTable<JsonSchema, DefaultFillPlan> _plans = new();

    /// <inheritdoc/>
    public AppendedEvent Fill(AppendedEvent @event, JsonSchema schema)
    {
        var plan = PlanFor(schema);
        if (plan.IsEmpty)
        {
            return @event;
        }

        var filled = plan.Fill(@event.Content);
        return filled is null ? @event : @event with { Content = filled };
    }

    /// <inheritdoc/>
    public AppendedEvent FillGenerations(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> eventTypeSchemas)
    {
        Dictionary<int, string>? changed = null;
        foreach (var (generation, content) in @event.GenerationalContent)
        {
            if (FillSerializedContent(@event.Context.EventType.Id, (uint)generation, content, eventTypeSchemas) is { } filled)
            {
                (changed ??= new(@event.GenerationalContent))[generation] = filled;
            }
        }

        return changed is null ? @event : @event with { GenerationalContent = changed };
    }

    AppendedEvent IEventContentDefaults.FillJoinHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> effectiveSchemas) =>
        FillJoinHistory(@event, effectiveSchemas);

    /// <inheritdoc cref="IEventContentDefaults.FillJoinHistory"/>
    protected AppendedEvent FillJoinHistory(AppendedEvent @event, IDictionary<EventType, EventTypeSchema> effectiveSchemas)
    {
        if (effectiveSchemas.Count == 0)
        {
            return @event;
        }

        var filled = FillGenerations(@event, effectiveSchemas);
        var typeId = @event.Context.EventType.Id;
        if (FillSerializedContent(typeId, EventTypeGeneration.First, @event.OriginalContent, effectiveSchemas) is { } original)
        {
            filled = filled with { OriginalContent = original };
        }

        if (!filled.Revisions.Any())
        {
            return filled;
        }

        return filled with
        {
            Revisions = filled.Revisions.Select(revision =>
                FillSerializedContent(typeId, revision.EventTypeGeneration, revision.Content, effectiveSchemas) is { } content
                    ? revision with { Content = content }
                    : revision).ToArray()
        };
    }

    static bool TryReadObject(string content, out JsonObject? json)
    {
        try
        {
            json = JsonNode.Parse(content) as JsonObject;
            return json is not null;
        }
        catch (JsonException)
        {
            json = null;
            return false;
        }
    }

    string? FillSerializedContent(EventTypeId typeId, EventTypeGeneration generation, string content, IDictionary<EventType, EventTypeSchema> schemas)
    {
        if (string.IsNullOrEmpty(content) || !schemas.TryGetValue(new(typeId, generation), out var schema))
        {
            return null;
        }

        var plan = PlanFor(schema.Schema);
        return !plan.IsEmpty && TryReadObject(content, out var json) && plan.Fill(json!) ? json!.ToJsonString() : null;
    }

    DefaultFillPlan PlanFor(JsonSchema schema) => _plans.GetValue(schema, schema => DefaultFillPlan.For(schema, typeFormats));
}
