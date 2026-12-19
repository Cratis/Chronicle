// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Schema;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;
using Cratis.Chronicle.Contracts.Events;
using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Schemas;

public partial class JsonSchemaGenerator
{
    /// <summary>
    /// Collects defaults separately from the schema text sent by earlier clients.
    /// </summary>
    /// <param name="type">The event type.</param>
    /// <param name="schema">The schema being sent.</param>
    /// <param name="generation">The wire generation to populate.</param>
    /// <param name="eventTypes">The event type resolver used by event serialization.</param>
    internal void CollectEventPropertyDefaults(Type type, JsonSchema schema, EventTypeGenerationDefinition generation, IEventTypes eventTypes)
    {
        var declarations = DefaultOnlyPropertyRefinement.Properties(schema.Node).ToDictionary(entry => entry.Path, entry => entry.Node);
        var instances = new Dictionary<Type, object?>();
        EventTypesInScope.Use(eventTypes, () => _serializerOptions.GetJsonSchemaAsNode(type, new JsonSchemaExporterOptions
        {
            TreatNullObliviousAsNonNullable = true,
            TransformSchemaNode = (context, node) =>
            {
                CollectObjectDefaults(context, node, declarations, (generation, instances));
                return node;
            }
        }));
    }

    void CollectObjectDefaults(
        JsonSchemaExporterContext context,
        JsonNode node,
        Dictionary<string, JsonNode?> declarations,
        (EventTypeGenerationDefinition Generation, Dictionary<Type, object?> Instances) result)
    {
        if (context.TypeInfo.Kind != JsonTypeInfoKind.Object || node is not JsonObject obj || obj["properties"] is not JsonObject)
        {
            return;
        }

        var path = string.Concat(context.Path.ToArray().Select(segment => $"/{DefaultOnlyPropertyRefinement.Escape(segment)}"));
        foreach (var property in context.TypeInfo.Properties)
        {
            var pointer = $"{path}/properties/{DefaultOnlyPropertyRefinement.Escape(property.Name)}";
            if (!declarations.TryGetValue(pointer, out var declaration))
            {
                continue;
            }

            if (!property.PropertyType.IsValueType && !property.IsGetNullable)
            {
                result.Generation.PropertiesRequiringDefaults.Add(pointer);
            }

            if (GetDefault(property, declaration, context.TypeInfo, result.Instances) is { } proposed and not "null")
            {
                result.Generation.PropertyDefaults[pointer] = proposed;
            }
        }
    }

    static object? TryCreateDefaultInstance(JsonTypeInfo typeInfo)
    {
        try
        {
            if (typeInfo.CreateObject is { } create)
            {
                return create();
            }

            var constructors = typeInfo.Type.GetConstructors(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            var constructor = constructors.FirstOrDefault(candidate => candidate.IsDefined(typeof(JsonConstructorAttribute))) ??
                constructors.SingleOrDefault(candidate => candidate.IsPublic);
            var parameters = constructor?.GetParameters();
            return parameters?.All(parameter => parameter.HasDefaultValue) == true
                ? constructor!.Invoke(parameters.Select(parameter => parameter.DefaultValue).ToArray())
                : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A default instance is an inference aid, not a prerequisite for registering an existing property.
            return null;
        }
    }

    string? GetDefault(JsonPropertyInfo property, JsonNode? declaration, JsonTypeInfo declaringType, Dictionary<Type, object?> instances)
    {
        if (declaration is JsonObject schema && schema.TryGetPropertyValue("default", out var inline))
        {
            return inline?.ToJsonString() ?? "null";
        }

        try
        {
            if (property.AssociatedParameter is { HasDefaultValue: true } parameter)
            {
                return JsonSerializer.Serialize(parameter.DefaultValue, property.PropertyType, _serializerOptions);
            }

            var value = ReadInitializer(property, declaringType, instances);
            return value is not null || property.PropertyType.IsValueType
                ? JsonSerializer.Serialize(value, property.PropertyType, _serializerOptions)
                : null;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // A getter or converter may need a fully initialized instance. Do not infer a value in that case.
            return null;
        }
    }

    static object? ReadInitializer(JsonPropertyInfo property, JsonTypeInfo declaringType, Dictionary<Type, object?> instances)
    {
        if (!instances.TryGetValue(declaringType.Type, out var instance))
        {
            instance = TryCreateDefaultInstance(declaringType);
            instances.Add(declaringType.Type, instance);
        }
        return (instance is null ? null : property.Get?.Invoke(instance)) ??
            (property.PropertyType.IsValueType ? Array.CreateInstance(property.PropertyType, 1).GetValue(0) : null);
    }
}
