// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Events;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// Describes a synthetic event type and its JSON schema.
/// </summary>
/// <param name="Id">The synthetic event type ID.</param>
/// <param name="Generation">The event type generation.</param>
/// <param name="EventSourceTypeIndex">The index of the group that emits this event type.</param>
/// <param name="Properties">The number of string properties.</param>
/// <param name="Schema">The JSON schema for this generation.</param>
public sealed record ShapeEventType(string Id, uint Generation, int EventSourceTypeIndex, int Properties, string Schema)
{
    /// <summary>
    /// Creates an event type registration for the supplied event store.
    /// </summary>
    /// <param name="eventStore">The name to include in the registration.</param>
    /// <returns>The registration for this event type.</returns>
    public EventTypeRegistration ToRegistration(string eventStore) => new()
    {
        EventStore = eventStore,
        Type = new() { Id = Id, Generation = Generation },
        Owner = EventTypeOwner.Client,
        Source = EventTypeSource.Code,
        Visibility = EventTypeVisibility.Unspecified,
        Generations = [new() { Generation = Generation, Schema = Schema }],
        Migrations = []
    };
}
