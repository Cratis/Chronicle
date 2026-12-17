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
            if (string.IsNullOrEmpty(content) ||
                !eventTypeSchemas.TryGetValue(new(@event.Context.EventType.Id, (uint)generation), out var schema))
            {
                continue;
            }

            var plan = PlanFor(schema.Schema);
            if (plan.IsEmpty || !TryReadObject(content, out var json) || !plan.Fill(json!))
            {
                continue;
            }

            (changed ??= new(@event.GenerationalContent))[generation] = json!.ToJsonString();
        }

        return changed is null ? @event : @event with { GenerationalContent = changed };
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

    DefaultFillPlan PlanFor(JsonSchema schema) => _plans.GetValue(schema, schema => DefaultFillPlan.For(schema, typeFormats));
}
