// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text.Json;
using Cratis.Chronicle.Benchmarks.Shape;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Contracts.Sequences;

namespace Cratis.Chronicle.Chaos;

/// <summary>Uses a root event and its projected p0 value as a fresh, keyed recovery receipt.</summary>
/// <param name="shape">The shape defining the marker and its target projection.</param>
internal sealed class ShapeMarkerContract(ShapeContracts shape)
{
    readonly ShapeProjection _projection = shape.Catalog.Projections[0];

    /// <summary>Distinguishes the exact marker from absent, stale or unrelated model data.</summary>
    /// <param name="model">The available materialized model.</param>
    /// <param name="marker">The acknowledged marker.</param>
    /// <returns>Whether the exact marker value was projected.</returns>
    internal static bool Matches(string? model, ShapeMarker marker)
    {
        if (string.IsNullOrEmpty(model)) return false;
        using var json = JsonDocument.Parse(model);
        return json.RootElement.ValueKind == JsonValueKind.Object &&
               json.RootElement.TryGetProperty("p0", out var value) &&
               value.ValueKind == JsonValueKind.String && value.ValueEquals(marker.Value);
    }

    /// <summary>Builds a new source with unique values even for constrained shape properties.</summary>
    /// <param name="marker">The marker payload and namespace.</param>
    /// <returns>A new event append request.</returns>
    internal AppendRequest Append(ShapeMarker marker)
    {
        var eventType = shape.Catalog.EventTypes.First(type => type.Id == _projection.EventTypeIds[0]);
        var source = shape.Catalog.EventSourceTypes[eventType.EventSourceTypeIndex];
        var content = Enumerable.Range(0, eventType.Properties).ToDictionary(
            index => string.Create(CultureInfo.InvariantCulture, $"p{index}"),
            _ => marker.Value);
        return new()
        {
            EventStore = shape.EventStore,
            Namespace = marker.Namespace,
            EventSequenceId = "event-log",
            EventSourceId = marker.Value,
            EventSourceType = source.IsExplicit ? source.Name : "Default",
            EventStreamType = source.StreamType ?? "All",
            EventStreamId = source.StreamType is null ? "Default" : "stream-0",
            EventType = new() { Id = eventType.Id, Generation = eventType.Generation },
            Content = JsonSerializer.Serialize(content),
            Occurred = DateTimeOffset.UtcNow
        };
    }

    /// <summary>Queries the materialized projection at the marker's unique key.</summary>
    /// <param name="marker">The marker to locate.</param>
    /// <returns>A keyed materialized read request.</returns>
    internal GetInstanceByKeyRequest Read(ShapeMarker marker) => new()
    {
        EventStore = shape.EventStore,
        Namespace = marker.Namespace,
        EventSequenceId = "event-log",
        ReadModelIdentifier = _projection.ReadModel,
        ReadModelKey = marker.Value
    };
}
